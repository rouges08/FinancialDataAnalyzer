using System.Diagnostics;
using System.Threading.Channels;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.Utilities;
using FinancialDataAnalyzer.Workers;

namespace FinancialDataAnalyzer.Runners;

/// <summary>
/// Modalità CONCORRENTE a pipeline produttori-consumatori (RF-08):
///
///   file --> [produttore: task di caricamento, max L insieme] --> Channel&lt;SeriesData&gt; (capacità C)
///        --> [N consumatori: calcolo indicatori] --> Channel&lt;AnalysisResult&gt; --> [aggregatore]
///
/// Terminazione ordinata a catena: il produttore chiude il canale delle serie quando ha finito;
/// i consumatori escono quando il canale è chiuso e vuoto; quando TUTTI i consumatori sono
/// usciti si chiude il canale dei risultati; allora termina anche l'aggregatore.
/// </summary>
public sealed class PipelineRunner(SeriesLoader loader) : IAnalysisRunner
{
    public string Name => "Pipeline concorrente";

    public async Task<RunSummary> RunAsync(IReadOnlyList<string> files, AppSettingsSnapshot settings, bool showProgress, CancellationToken ct)
    {
        var stats = new PipelineStats();
        stats.SetFilesFound(files.Count);
        var errors = new ErrorLog();
        var analyzer = SeriesAnalyzer.FromSettings(settings);

        // Token dell'esecuzione: si annulla se lo chiede l'utente (token collegato) OPPURE se un
        // componente fallisce in modo imprevisto. Così nessun task resta bloccato su un canale
        // pieno o vuoto aspettando qualcuno che non c'è più.
        using var runCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = runCts.Token;

        // Canali LIMITATI con FullMode.Wait: chi scrive in un canale pieno aspetta (backpressure),
        // quindi in memoria ci sono al massimo C serie in attesa, qualunque sia il numero di file.
        var seriesChannel = Channel.CreateBounded<SeriesData>(new BoundedChannelOptions(settings.ChannelCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = false,
            SingleReader = settings.Consumers == 1,
        });
        var resultChannel = Channel.CreateBounded<AnalysisResult>(new BoundedChannelOptions(settings.ChannelCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = settings.Consumers == 1,
            SingleReader = true,
        });

        var clock = Stopwatch.StartNew();
        var loadTime = TimeSpan.Zero;

        // Se un componente lancia un'eccezione imprevista, annulla tutta l'esecuzione e la rilancia.
        async Task Guard(Func<Task> body)
        {
            try
            {
                await body();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await runCts.CancelAsync();
                throw;
            }
        }

        // --- Produttore ---
        var producer = new SeriesLoaderProducer(loader, settings, stats, errors);
        var producerTask = Task.Run(() => Guard(async () =>
        {
            try
            {
                await producer.RunAsync(files, seriesChannel.Writer, token);
            }
            finally
            {
                loadTime = clock.Elapsed; // letto solo dopo aver atteso questo task
            }
        }));

        // --- Consumatori (CPU-bound: avviati con Task.Run sul thread pool) ---
        var consumerTasks = new Task[settings.Consumers];
        for (var i = 0; i < consumerTasks.Length; i++)
        {
            var consumer = new AnalysisConsumer(analyzer, stats, errors);
            consumerTasks[i] = Task.Run(() => Guard(() => consumer.RunAsync(seriesChannel.Reader, resultChannel.Writer, token)));
        }
        var consumersDone = CloseWhenAllDone(consumerTasks, resultChannel.Writer);

        // --- Aggregatore ---
        var aggregator = new ResultAggregator();
        var aggregatorTask = Task.Run(() => Guard(() => aggregator.RunAsync(resultChannel.Reader, token)));

        // --- Avanzamento (fermato con un token separato quando la pipeline ha finito) ---
        using var reporterStop = new CancellationTokenSource();
        var reporterTask = showProgress
            ? new ProgressReporter(stats, () => seriesChannel.Reader.Count, clock).RunAsync(reporterStop.Token)
            : Task.CompletedTask;

        var pipeline = new[] { producerTask, consumersDone, aggregatorTask };
        try
        {
            await Task.WhenAll(pipeline);
        }
        catch
        {
            // Le eccezioni non vanno perse: vengono raccolte qui sotto da tutti i task.
        }

        await reporterStop.CancelAsync();
        await reporterTask;
        clock.Stop();

        var unexpected = pipeline
            .Where(t => t.IsFaulted)
            .SelectMany(t => t.Exception!.Flatten().InnerExceptions)
            .Where(e => e is not OperationCanceledException)
            .Select(e => $"{e.GetType().Name}: {e.Message}")
            .Distinct()
            .ToArray();

        return new RunSummary
        {
            Mode = Name,
            Settings = settings,
            FilesFound = files.Count,
            FilesLoaded = stats.FilesLoaded,
            Results = aggregator.Results.ToArray(),
            Errors = errors.Snapshot(),
            LoadTime = loadTime,
            ComputeTime = TimeSpan.FromTicks(aggregator.Results.Sum(r => r.Elapsed.Ticks)),
            TotalTime = clock.Elapsed,
            PhasesOverlap = true,
            IsPartial = ct.IsCancellationRequested || unexpected.Length > 0,
            UnexpectedErrors = unexpected,
        };
    }

    /// <summary>Attende tutti i consumatori e POI chiude il canale dei risultati (sempre, anche in caso di errore).</summary>
    private static async Task CloseWhenAllDone(Task[] consumers, ChannelWriter<AnalysisResult> results)
    {
        try
        {
            await Task.WhenAll(consumers);
        }
        finally
        {
            results.TryComplete();
        }
    }
}
