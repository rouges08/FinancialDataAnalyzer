using System.Diagnostics;
using FinancialDataAnalyzer.UI;
using FinancialDataAnalyzer.Utilities;

namespace FinancialDataAnalyzer.Workers;

/// <summary>
/// Ogni 250 ms ridisegna la riga di avanzamento leggendo i contatori condivisi.
/// Legge soltanto, non modifica nulla. Usa PeriodicTimer: un'attesa asincrona che non
/// blocca thread e che si interrompe con il token.
/// </summary>
public sealed class ProgressReporter(PipelineStats stats, Func<int> queuedItems, Stopwatch clock)
{
    public async Task RunAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
                Print();
        }
        catch (OperationCanceledException)
        {
            // fermato dal runner: normale
        }
        finally
        {
            Print();
            SafeConsole.EndStatus();
        }
    }

    private void Print() =>
        SafeConsole.WriteStatus(
            $"File {stats.FilesLoaded + stats.FilesFailed}/{stats.FilesFound} (scartati {stats.FilesFailed}) | " +
            $"in coda {queuedItems()} | elaborati {stats.SeriesProcessed} | " +
            $"{clock.Elapsed.TotalSeconds:F1} s | Esc/Q per interrompere");
}
