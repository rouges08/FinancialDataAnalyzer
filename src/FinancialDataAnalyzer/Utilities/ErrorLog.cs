using System.Collections.Concurrent;
using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Utilities;

/// <summary>
/// Registro degli errori scritto da più task contemporaneamente.
/// ConcurrentQueue è una coda thread-safe senza lock espliciti: Enqueue può essere chiamato
/// da qualunque numero di thread senza perdere elementi.
/// </summary>
public sealed class ErrorLog
{
    private readonly ConcurrentQueue<ProcessingError> _errors = new();

    public void Add(ProcessingError error) => _errors.Enqueue(error);

    public int Count => _errors.Count;

    /// <summary>Copia degli errori ordinata per file, per avere un output stabile.</summary>
    public IReadOnlyList<ProcessingError> Snapshot() =>
        _errors.OrderBy(e => e.Source, StringComparer.Ordinal).ToArray();
}
