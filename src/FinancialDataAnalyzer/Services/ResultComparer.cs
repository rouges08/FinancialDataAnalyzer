using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Services;

/// <summary>
/// Verifica che due esecuzioni abbiano prodotto gli stessi risultati (RNF-02).
/// Il confronto è ESATTO, senza tolleranza: ogni serie è sempre calcolata per intero da un
/// solo thread con le stesse funzioni, quindi i double devono coincidere bit per bit.
/// Se non coincidono, c'è un errore di concorrenza (es. dati condivisi modificati).
/// </summary>
public static class ResultComparer
{
    /// <summary>Null se i risultati coincidono, altrimenti la descrizione della prima differenza.</summary>
    public static string? Compare(RunSummary expected, RunSummary actual)
    {
        if (expected.Results.Count != actual.Results.Count)
            return $"{actual.Mode}: {actual.Results.Count} titoli invece di {expected.Results.Count}";
        if (expected.Errors.Count != actual.Errors.Count)
            return $"{actual.Mode}: {actual.Errors.Count} file scartati invece di {expected.Errors.Count}";

        var a = expected.Results.OrderBy(r => r.Ticker, StringComparer.Ordinal).ToArray();
        var b = actual.Results.OrderBy(r => r.Ticker, StringComparer.Ordinal).ToArray();
        for (var i = 0; i < a.Length; i++)
        {
            if (a[i].Ticker != b[i].Ticker)
                return $"{actual.Mode}: titolo {b[i].Ticker} al posto di {a[i].Ticker}";
            foreach (var (name, value) in a[i].Indicators.Values)
            {
                var other = b[i].Indicators[name];
                // double.Equals considera uguali due NaN (l'operatore == no).
                if (!value.Equals(other))
                    return $"{actual.Mode}: {a[i].Ticker} {name} = {other} invece di {value}";
            }
        }
        return null;
    }
}
