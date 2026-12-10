using System.Diagnostics;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.UI;

namespace FinancialDataAnalyzer.Runners;

/// <summary>
/// Modalità di RIFERIMENTO: un file alla volta, lettura sincrona e calcolo nello stesso thread,
/// senza canali, semafori o task paralleli. Serve a misurare lo speedup delle altre modalità.
/// Viene eseguita dentro Task.Run solo per non bloccare il thread della console (RNF-04).
/// </summary>
public sealed class SequentialRunner(SeriesLoader loader) : IAnalysisRunner
{
    public string Name => "Sequenziale";

    public Task<RunSummary> RunAsync(IReadOnlyList<string> files, AppSettingsSnapshot settings, bool showProgress, CancellationToken ct) =>
        Task.Run(() => Run(files, settings, showProgress, ct), CancellationToken.None);

    private RunSummary Run(IReadOnlyList<string> files, AppSettingsSnapshot settings, bool showProgress, CancellationToken ct)
    {
        var analyzer = SeriesAnalyzer.FromSettings(settings);
        var total = Stopwatch.StartNew();
        var loadWatch = new Stopwatch();
        var computeWatch = new Stopwatch();
        var lastPrint = Stopwatch.StartNew();
        var results = new List<AnalysisResult>(files.Count);
        var errors = new List<ProcessingError>();
        var loaded = 0;
        var partial = false;

        for (var i = 0; i < files.Count; i++)
        {
            if (ct.IsCancellationRequested) // interruzione cooperativa, controllata tra un file e l'altro
            {
                partial = true;
                break;
            }

            loadWatch.Start();
            var outcome = loader.Load(files[i], settings);
            loadWatch.Stop();

            if (outcome.Error is not null)
            {
                errors.Add(outcome.Error);
            }
            else
            {
                loaded++;
                computeWatch.Start();
                try
                {
                    results.Add(analyzer.Analyze(outcome.Series!));
                }
                catch (Exception ex)
                {
                    errors.Add(new ProcessingError(Path.GetFileName(files[i]), ErrorKind.Calculation, ex.Message));
                }
                computeWatch.Stop();
            }

            if (showProgress && lastPrint.ElapsedMilliseconds >= 250)
            {
                SafeConsole.WriteStatus($"File {i + 1}/{files.Count} (scartati {errors.Count}) | {total.Elapsed.TotalSeconds:F1} s | Esc/Q per interrompere");
                lastPrint.Restart();
            }
        }

        if (showProgress)
            SafeConsole.EndStatus();

        return new RunSummary
        {
            Mode = Name,
            Settings = settings,
            FilesFound = files.Count,
            FilesLoaded = loaded,
            Results = results,
            Errors = errors.OrderBy(e => e.Source, StringComparer.Ordinal).ToArray(),
            LoadTime = loadWatch.Elapsed,
            ComputeTime = computeWatch.Elapsed,
            TotalTime = total.Elapsed,
            IsPartial = partial,
        };
    }
}
