using System.Diagnostics;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services.Indicators;

namespace FinancialDataAnalyzer.Services;

/// <summary>
/// Applica tutti gli indicatori a una serie. Non ha stato modificabile: la lista degli
/// indicatori è fissata nel costruttore e gli indicatori sono funzioni pure. Per questo le
/// tre modalità (sequenziale, pipeline, parallela) usano lo STESSO oggetto, anche da più
/// thread insieme, e producono risultati identici.
/// </summary>
public sealed class SeriesAnalyzer(IReadOnlyList<IIndicator> indicators)
{
    public IReadOnlyList<IIndicator> Indicators { get; } = indicators;

    /// <summary>Crea l'analizzatore con gli indicatori configurati nei parametri.</summary>
    public static SeriesAnalyzer FromSettings(AppSettingsSnapshot s) => new(
    [
        new TotalReturn(),
        new SimpleMovingAverage(s.SmaShort),
        new ExponentialMovingAverage(s.EmaPeriod),
        new RelativeStrengthIndex(s.RsiPeriod),
        new AnnualizedVolatility(s.VolatilityWindow),
        new MaxDrawdown(),
        new MovingAverageCrossover(s.SmaShort, s.SmaLong),
        new MonteCarloValueAtRisk(s.MonteCarloSimulations, s.MonteCarloHorizon, s.Seed),
    ]);

    public AnalysisResult Analyze(SeriesData series)
    {
        var watch = Stopwatch.StartNew();
        var values = new Dictionary<string, double>(Indicators.Count);
        foreach (var indicator in Indicators)
            values[indicator.Name] = indicator.Compute(series);
        return new AnalysisResult(series.Ticker, series.Length, new IndicatorSet(values), watch.Elapsed);
    }
}
