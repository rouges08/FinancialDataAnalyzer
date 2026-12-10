using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Services;

/// <summary>Controlla la coerenza di una serie letta (RF-05). Funzione pura, quindi thread-safe.</summary>
public sealed class SeriesValidator
{
    /// <summary>Restituisce null se la serie è valida, altrimenti il motivo dello scarto.</summary>
    public string? Validate(SeriesData series)
    {
        var bars = series.Bars;
        if (bars.Length < 2)
            return $"servono almeno 2 righe di dati, trovate {bars.Length}";

        for (var i = 0; i < bars.Length; i++)
        {
            var b = bars[i];
            var row = i + 2; // +1 per l'intestazione, +1 perché le righe partono da 1
            if (!IsPositive(b.Open) || !IsPositive(b.High) || !IsPositive(b.Low) || !IsPositive(b.Close))
                return $"riga {row}: prezzi non positivi o non finiti";
            if (b.Volume < 0)
                return $"riga {row}: volume negativo";
            if (b.High < Math.Max(b.Open, b.Close) || b.Low > Math.Min(b.Open, b.Close))
                return $"riga {row}: High/Low incoerenti con Open/Close";
            if (i > 0 && b.Date <= bars[i - 1].Date)
                return $"riga {row}: date non strettamente crescenti";
        }
        return null;
    }

    private static bool IsPositive(double value) => double.IsFinite(value) && value > 0;
}
