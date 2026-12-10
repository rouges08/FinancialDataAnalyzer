using System.Threading.Channels;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.Utilities;

namespace FinancialDataAnalyzer.Workers;

/// <summary>
/// CONSUMATORE della pipeline (ne esistono N). Preleva una serie alla volta dal canale
/// ("work pulling": chi finisce prima prende la successiva, quindi il carico si bilancia da solo),
/// calcola gli indicatori e invia il risultato all'aggregatore.
/// Il canale consegna ogni serie a UN SOLO consumatore e in ordine FIFO: nessuna serie viene
/// persa, elaborata due volte o lasciata indietro (niente starvation degli elementi).
/// </summary>
public sealed class AnalysisConsumer(SeriesAnalyzer analyzer, PipelineStats stats, ErrorLog errors)
{
    public async Task RunAsync(ChannelReader<SeriesData> input, ChannelWriter<AnalysisResult> output, CancellationToken ct)
    {
        // ReadAllAsync termina quando il canale è stato chiuso dal produttore ED è vuoto.
        await foreach (var series in input.ReadAllAsync(ct))
        {
            AnalysisResult result;
            try
            {
                result = analyzer.Analyze(series); // lavoro CPU-bound
            }
            catch (Exception ex)
            {
                // Un errore su una serie non deve uccidere il consumatore: se tutti i consumatori
                // morissero, il produttore resterebbe bloccato sul canale pieno.
                errors.Add(new ProcessingError(Path.GetFileName(series.SourceFile), ErrorKind.Calculation, ex.Message));
                continue;
            }

            await output.WriteAsync(result, ct);
            stats.SeriesDone();
        }
    }
}
