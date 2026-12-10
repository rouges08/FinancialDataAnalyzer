namespace FinancialDataAnalyzer.Models;

/// <summary>
/// Una riga della serie storica (una "barra" giornaliera).
/// È uno struct immutabile: occupa poca memoria negli array lunghi e può essere
/// letto da più thread contemporaneamente senza sincronizzazione.
/// </summary>
public readonly record struct PriceBar(
    DateOnly Date,
    double Open,
    double High,
    double Low,
    double Close,
    long Volume);
