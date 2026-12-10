using System.Threading.Channels;
using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Workers;

/// <summary>
/// Unico lettore del canale dei risultati. La lista è privata e la modifica SOLO questo task:
/// un dato con un solo proprietario non ha race condition, quindi non serve alcun lock
/// (stesso principio del "modello ad attori").
/// </summary>
public sealed class ResultAggregator
{
    private readonly List<AnalysisResult> _results = [];

    public async Task RunAsync(ChannelReader<AnalysisResult> input, CancellationToken ct)
    {
        await foreach (var result in input.ReadAllAsync(ct))
            _results.Add(result);
    }

    /// <summary>Da leggere solo DOPO che <see cref="RunAsync"/> è terminato.</summary>
    public IReadOnlyList<AnalysisResult> Results => _results;
}
