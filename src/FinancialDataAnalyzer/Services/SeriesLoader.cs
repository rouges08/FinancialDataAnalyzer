using System.Diagnostics;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Utilities;

namespace FinancialDataAnalyzer.Services;

/// <summary>Esito del caricamento di un file: o una serie valida, o un errore.</summary>
public sealed record LoadOutcome(SeriesData? Series, ProcessingError? Error)
{
    public static LoadOutcome Ok(SeriesData series) => new(series, null);
    public static LoadOutcome Fail(string file, ErrorKind kind, string message) =>
        new(null, new ProcessingError(Path.GetFileName(file), kind, message));
}

/// <summary>
/// Carica UN file: lettura + validazione + timeout + classificazione degli errori.
/// Gli errori attesi (formato, validazione, timeout, I/O) diventano un <see cref="LoadOutcome"/>
/// di errore e NON interrompono l'elaborazione degli altri file (RF-06).
/// L'unica eccezione propagata è la cancellazione richiesta dall'utente.
/// </summary>
public sealed class SeriesLoader(CsvSeriesReader reader, SeriesValidator validator)
{
    public async Task<LoadOutcome> LoadAsync(string file, AppSettingsSnapshot settings, CancellationToken userToken)
    {
        // Token di timeout COLLEGATO a quello dell'utente: si annulla per timeout o per interruzione.
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(userToken);
        timeoutCts.CancelAfter(settings.FileTimeoutMs);
        try
        {
            var series = await reader.ReadAsync(file, settings.SimulatedIoDelayMs, timeoutCts.Token);
            return Validate(file, series);
        }
        catch (OperationCanceledException) when (!userToken.IsCancellationRequested)
        {
            // Il token dell'utente NON è annullato: allora è scaduto il timeout di questo file.
            return LoadOutcome.Fail(file, ErrorKind.Timeout, $"caricamento oltre {settings.FileTimeoutMs} ms");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Classify(file, ex);
        }
    }

    /// <summary>Versione sincrona per la modalità sequenziale (il timeout si può solo verificare a posteriori).</summary>
    public LoadOutcome Load(string file, AppSettingsSnapshot settings)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var series = reader.Read(file, settings.SimulatedIoDelayMs);
            if (watch.ElapsedMilliseconds > settings.FileTimeoutMs)
                return LoadOutcome.Fail(file, ErrorKind.Timeout, $"caricamento oltre {settings.FileTimeoutMs} ms");
            return Validate(file, series);
        }
        catch (Exception ex)
        {
            return Classify(file, ex);
        }
    }

    /// <summary>
    /// Carica tutti i file in modo asincrono, con al massimo <c>ConcurrentReaders</c> file aperti
    /// insieme (SemaphoreSlim). Usato dalla modalità parallela, che separa caricamento e calcolo.
    /// </summary>
    public async Task<(SeriesData[] Series, bool Cancelled)> LoadAllAsync(
        IReadOnlyList<string> files, AppSettingsSnapshot settings, ErrorLog errors, PipelineStats stats, CancellationToken ct)
    {
        using var readers = new SemaphoreSlim(settings.ConcurrentReaders, settings.ConcurrentReaders);
        // Ogni task scrive solo nella "sua" cella: nessuna cella ha due scrittori, quindi niente lock.
        var slots = new SeriesData?[files.Count];

        var tasks = files.Select(async (file, index) =>
        {
            LoadOutcome outcome;
            await readers.WaitAsync(ct);
            try
            {
                outcome = await LoadAsync(file, settings, ct);
            }
            finally
            {
                readers.Release(); // sempre, anche in caso di eccezione: altrimenti i posti si esauriscono
            }

            if (outcome.Error is not null)
            {
                errors.Add(outcome.Error);
                stats.FileFailed();
            }
            else
            {
                slots[index] = outcome.Series;
                stats.FileLoaded();
            }
        }).ToArray(); // ToArray avvia subito tutti i task

        var cancelled = false;
        try
        {
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
        return (slots.Where(s => s is not null).Select(s => s!).ToArray(), cancelled);
    }

    private LoadOutcome Validate(string file, SeriesData series)
    {
        var problem = validator.Validate(series);
        return problem is null ? LoadOutcome.Ok(series) : LoadOutcome.Fail(file, ErrorKind.Validation, problem);
    }

    private static LoadOutcome Classify(string file, Exception ex) => ex switch
    {
        FormatException or InvalidDataException => LoadOutcome.Fail(file, ErrorKind.Format, ex.Message),
        IOException or UnauthorizedAccessException => LoadOutcome.Fail(file, ErrorKind.IO, ex.Message),
        _ => LoadOutcome.Fail(file, ErrorKind.Format, $"{ex.GetType().Name}: {ex.Message}"),
    };
}
