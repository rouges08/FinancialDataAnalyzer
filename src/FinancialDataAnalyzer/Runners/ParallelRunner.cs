using System.Diagnostics;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.Utilities;
using FinancialDataAnalyzer.Workers;

namespace FinancialDataAnalyzer.Runners;

/// <summary>
/// Modalità PARALLELA (area E): due fasi nette.
/// Fase 1: caricamento asincrono di tutte le serie in memoria (stesso limite SemaphoreSlim).
/// Fase 2: calcolo degli indicatori con Parallel.ForEach e MaxDegreeOfParallelism.
/// Il risultato della serie i va nella cella i di un array: ogni cella ha un solo scrittore,
/// quindi non c'è contesa e non serve alcun lock (partizionamento dei dati).
/// </summary>
public sealed class ParallelRunner(SeriesLoader loader) : IAnalysisRunner
{
    public string Name => "Parallela";

    public async Task<RunSummary> RunAsync(IReadOnlyList<string> files, AppSettingsSnapshot settings, bool showProgress, CancellationToken ct)
    {
        var stats = new PipelineStats();
        stats.SetFilesFound(files.Count);
        var errors = new ErrorLog();
        var analyzer = SeriesAnalyzer.FromSettings(settings);
        var total = Stopwatch.StartNew();

        using var reporterStop = new CancellationTokenSource();
        var reporterTask = showProgress
            ? new ProgressReporter(stats, () => 0, total).RunAsync(reporterStop.Token)
            : Task.CompletedTask;

        // --- Fase 1: caricamento ---
        var loadWatch = Stopwatch.StartNew();
        var (series, cancelled) = await loader.LoadAllAsync(files, settings, errors, stats, ct);
        loadWatch.Stop();

        // --- Fase 2: calcolo parallelo ---
        var computeWatch = Stopwatch.StartNew();
        var slots = new AnalysisResult?[series.Length];
        if (!cancelled)
        {
            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = settings.DegreeOfParallelism,
                CancellationToken = ct,
            };
            try
            {
                // Parallel.ForEach blocca il thread che lo chiama (lo usa come uno dei worker):
                // lo eseguiamo dentro Task.Run per non bloccare il thread della console.
                await Task.Run(() => Parallel.ForEach(series, options, (item, _, index) =>
                {
                    try
                    {
                        slots[index] = analyzer.Analyze(item);
                        stats.SeriesDone();
                    }
                    catch (Exception ex)
                    {
                        errors.Add(new ProcessingError(Path.GetFileName(item.SourceFile), ErrorKind.Calculation, ex.Message));
                    }
                }), CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
        }
        computeWatch.Stop();

        await reporterStop.CancelAsync();
        await reporterTask;

        return new RunSummary
        {
            Mode = $"{Name} (grado {settings.DegreeOfParallelism})",
            Settings = settings,
            FilesFound = files.Count,
            FilesLoaded = series.Length,
            Results = slots.Where(r => r is not null).Select(r => r!).ToArray(),
            Errors = errors.Snapshot(),
            LoadTime = loadWatch.Elapsed,
            ComputeTime = computeWatch.Elapsed,
            TotalTime = total.Elapsed,
            IsPartial = cancelled || ct.IsCancellationRequested,
        };
    }
}
