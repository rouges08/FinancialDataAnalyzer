namespace FinancialDataAnalyzer.Models;

/// <summary>
/// Serie storica completa di un titolo. È il messaggio che i lettori inseriscono nel canale.
/// Convenzione del progetto: l'array <see cref="Bars"/> non viene MAI modificato dopo la
/// creazione, quindi l'oggetto può passare da un thread all'altro senza lock.
/// </summary>
public sealed record SeriesData(string Ticker, string SourceFile, PriceBar[] Bars)
{
    public int Length => Bars.Length;
}
