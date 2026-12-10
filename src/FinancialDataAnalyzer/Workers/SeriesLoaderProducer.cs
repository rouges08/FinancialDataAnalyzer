using System.Threading.Channels;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.Utilities;

namespace FinancialDataAnalyzer.Workers;

/// <summary>
/// PRODUTTORE della pipeline. Per ogni file avvia un task che:
/// 1) attende un posto nel SemaphoreSlim (al massimo N file aperti insieme: il disco è la risorsa limitata);
/// 2) carica e valida il file con timeout;
/// 3) RILASCIA il semaforo (prima di scrivere nel canale: mai tenere due risorse insieme);
/// 4) scrive la serie nel canale limitato, attendendo se è pieno (backpressure).
/// Quando tutti i task sono finiti chiude il canale, così i consumatori sanno che non arriverà altro.
/// </summary>
public sealed class SeriesLoaderProducer(SeriesLoader loader, AppSettingsSnapshot settings, PipelineStats stats, ErrorLog errors)
{
    public async Task RunAsync(IReadOnlyList<string> files, ChannelWriter<SeriesData> output, CancellationToken ct)
    {
        using var readers = new SemaphoreSlim(settings.ConcurrentReaders, settings.ConcurrentReaders);
        try
        {
            var tasks = new Task[files.Count];
            for (var i = 0; i < files.Count; i++)
                tasks[i] = LoadOneAsync(files[i], readers, output, ct);

            // Task.WhenAll attende TUTTI i task (anche se qualcuno fallisce) prima di propagare
            // l'errore: così il semaforo viene eliminato solo quando nessuno lo usa più.
            await Task.WhenAll(tasks);
        }
        finally
        {
            // Chiusura SEMPRE, anche in caso di errore o cancellazione: se il canale non venisse
            // chiuso, i consumatori resterebbero in attesa per sempre (blocco della pipeline).
            output.TryComplete();
        }
    }

    private async Task LoadOneAsync(string file, SemaphoreSlim readers, ChannelWriter<SeriesData> output, CancellationToken ct)
    {
        LoadOutcome outcome;
        await readers.WaitAsync(ct);   // attesa asincrona: il thread torna al pool
        try
        {
            outcome = await loader.LoadAsync(file, settings, ct);
        }
        finally
        {
            readers.Release();         // nel finally: un'eccezione non deve "rubare" un posto per sempre
        }

        if (outcome.Error is not null)
        {
            errors.Add(outcome.Error);
            stats.FileFailed();
            return;
        }

        stats.FileLoaded();
        // Se il buffer è pieno, WriteAsync attende (senza occupare un thread) che un consumatore
        // liberi un posto. Il token serve a sbloccare l'attesa in caso di interruzione o errore grave.
        await output.WriteAsync(outcome.Series!, ct);
    }
}
