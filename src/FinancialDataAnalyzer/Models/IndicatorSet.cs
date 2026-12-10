namespace FinancialDataAnalyzer.Models;

/// <summary>Nomi (chiavi) degli indicatori calcolati, usati da analisi, stampa ed esportazione.</summary>
public static class IndicatorNames
{
    public const string TotalReturn = "Rendimento";
    public const string Sma = "SMA";
    public const string Ema = "EMA";
    public const string Rsi = "RSI";
    public const string Volatility = "Volatilita";
    public const string MaxDrawdown = "MaxDrawdown";
    public const string Crossover = "Incrocio";
    public const string ValueAtRisk = "VaR95";
}

/// <summary>
/// Valori finali degli indicatori di un titolo. Immutabile: il dizionario viene copiato
/// nel costruttore e non è più modificabile dall'esterno.
/// </summary>
public sealed class IndicatorSet
{
    private readonly Dictionary<string, double> _values;

    public IndicatorSet(IReadOnlyDictionary<string, double> values)
    {
        _values = new Dictionary<string, double>(values);
    }

    /// <summary>Valore dell'indicatore, oppure NaN se non presente o non calcolabile.</summary>
    public double this[string name] => _values.TryGetValue(name, out var value) ? value : double.NaN;

    public IReadOnlyDictionary<string, double> Values => _values;
}
