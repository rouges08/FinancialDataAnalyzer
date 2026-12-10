using System.Globalization;
using System.Text;
using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Services;

/// <summary>Salva i risultati di un'analisi in un CSV nella cartella results/ (RF-14), con scrittura asincrona.</summary>
public sealed class ResultExporter
{
    private static readonly string[] Columns =
    [
        IndicatorNames.TotalReturn, IndicatorNames.Sma, IndicatorNames.Ema, IndicatorNames.Rsi,
        IndicatorNames.Volatility, IndicatorNames.MaxDrawdown, IndicatorNames.Crossover, IndicatorNames.ValueAtRisk,
    ];

    public async Task<string> ExportAsync(RunSummary summary, CancellationToken ct)
    {
        Directory.CreateDirectory("results");
        var path = Path.Combine("results", $"analisi_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

        var sb = new StringBuilder();
        sb.Append("Ticker,Barre,").AppendJoin(',', Columns).AppendLine();
        foreach (var result in summary.Results.OrderBy(r => r.Ticker, StringComparer.Ordinal))
        {
            sb.Append(result.Ticker).Append(',').Append(result.Bars.ToString(CultureInfo.InvariantCulture));
            foreach (var column in Columns)
                sb.Append(',').Append(result.Indicators[column].ToString("G10", CultureInfo.InvariantCulture));
            sb.AppendLine();
        }

        await File.WriteAllTextAsync(path, sb.ToString(), ct);
        return Path.GetFullPath(path);
    }
}
