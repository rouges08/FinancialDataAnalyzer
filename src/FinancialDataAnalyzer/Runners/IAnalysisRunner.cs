using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Runners;

/// <summary>
/// Una modalità di esecuzione dell'analisi. Tutte le modalità calcolano esattamente le stesse
/// cose con lo stesso <see cref="Services.SeriesAnalyzer"/>; cambia solo COME il lavoro viene
/// distribuito (un thread, pipeline di task, Parallel.ForEach). In caso di interruzione non
/// lanciano eccezioni: restituiscono un riepilogo con IsPartial = true.
/// </summary>
public interface IAnalysisRunner
{
    string Name { get; }

    Task<RunSummary> RunAsync(IReadOnlyList<string> files, AppSettingsSnapshot settings, bool showProgress, CancellationToken ct);
}
