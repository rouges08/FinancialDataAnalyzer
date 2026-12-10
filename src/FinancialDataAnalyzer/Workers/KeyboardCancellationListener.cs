namespace FinancialDataAnalyzer.Workers;

/// <summary>
/// Ascolta la tastiera durante un'operazione lunga: Esc o Q annullano il CancellationTokenSource.
/// Usa il polling di Console.KeyAvailable ogni 50 ms invece di Console.ReadKey, che bloccherebbe
/// un thread finché non viene premuto un tasto. L'interruzione è COOPERATIVA: questo task non
/// ferma nessuno, annulla soltanto il token; ogni componente lo controlla e si ferma da solo.
/// </summary>
public static class KeyboardCancellationListener
{
    public static async Task RunAsync(CancellationTokenSource toCancel, CancellationToken stop)
    {
        if (Console.IsInputRedirected)
            return; // input da file/pipe: nessuna tastiera da ascoltare

        try
        {
            while (!stop.IsCancellationRequested)
            {
                while (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(intercept: true).Key;
                    if (key is ConsoleKey.Escape or ConsoleKey.Q)
                    {
                        toCancel.Cancel();
                        return;
                    }
                }
                await Task.Delay(50, stop);
            }
        }
        catch (OperationCanceledException)
        {
            // operazione terminata: il listener viene fermato
        }
    }
}
