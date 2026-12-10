using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Runners;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.Utilities;
using FinancialDataAnalyzer.Workers;

namespace FinancialDataAnalyzer.UI;

/// <summary>
/// Menu principale (RF-01). Non contiene logica di elaborazione: smista le scelte, crea il
/// CancellationTokenSource di ogni operazione lunga e intercetta le eccezioni, così che nessun
/// errore faccia terminare il programma (RNF-05).
/// </summary>
public sealed class MainMenu(
    AppSettings settings,
    DatasetGenerator generator,
    SequentialRunner sequential,
    PipelineRunner pipeline,
    ParallelRunner parallel,
    BenchmarkRunner benchmark,
    ResultExporter exporter)
{
    private RunSummary? _lastRun;
    private BenchmarkReport? _lastBenchmark;

    public async Task RunAsync()
    {
        while (true)
        {
            PrintMenu();
            var choice = Console.ReadLine()?.Trim();
            if (choice is null || choice == "0")
                return; // 0 oppure fine dell'input

            try
            {
                switch (choice)
                {
                    case "1": await GenerateAsync(); break;
                    case "2": SettingsEditor.Edit(settings); break;
                    case "3": await AnalyzeAsync(pipeline); break;
                    case "4": await AnalyzeAsync(sequential); break;
                    case "5": await AnalyzeAsync(parallel); break;
                    case "6": await BenchmarkAsync(); break;
                    case "7": ShowLast(); break;
                    case "8": await ExportAsync(); break;
                    case "9": SelfCheck.Run(); break;
                    case "10": RaceConditionDemo.Run(); break;
                    default: SafeConsole.WriteLine("Scelta non valida.", ConsoleColor.Yellow); break;
                }
            }
            catch (OperationCanceledException)
            {
                SafeConsole.WriteLine("Operazione interrotta dall'utente.", ConsoleColor.Yellow);
            }
            catch (Exception ex)
            {
                SafeConsole.WriteLine($"Errore imprevisto: {ex.GetType().Name}: {ex.Message}", ConsoleColor.Red);
            }
        }
    }

    private static void PrintMenu()
    {
        SafeConsole.WriteLine();
        SafeConsole.WriteLine("========== FINANCIAL DATA ANALYZER ==========", ConsoleColor.Cyan);
        SafeConsole.WriteLine("  1. Genera dataset simulato");
        SafeConsole.WriteLine("  2. Configura parametri");
        SafeConsole.WriteLine("  3. Avvia analisi (pipeline concorrente)");
        SafeConsole.WriteLine("  4. Avvia analisi sequenziale");
        SafeConsole.WriteLine("  5. Avvia analisi parallela");
        SafeConsole.WriteLine("  6. Confronto prestazioni (benchmark)");
        SafeConsole.WriteLine("  7. Mostra ultimi risultati");
        SafeConsole.WriteLine("  8. Esporta ultimi risultati in CSV");
        SafeConsole.WriteLine("  9. Autoverifica degli indicatori");
        SafeConsole.WriteLine(" 10. Esperimento: race condition sui contatori");
        SafeConsole.WriteLine("  0. Esci");
        SafeConsole.Write("Scelta: ");
    }

    /// <summary>
    /// Esegue un'operazione annullabile: crea il CancellationTokenSource, avvia l'ascoltatore
    /// della tastiera (Esc/Q) e, alla fine, lo ferma e ne attende la chiusura PRIMA di eliminare
    /// il token (nessun task resta in vita oltre l'operazione).
    /// </summary>
    private static async Task<T> RunCancellableAsync<T>(Func<CancellationToken, Task<T>> operation)
    {
        using var cts = new CancellationTokenSource();
        using var listenerStop = new CancellationTokenSource();
        var listener = KeyboardCancellationListener.RunAsync(cts, listenerStop.Token);
        try
        {
            return await operation(cts.Token);
        }
        finally
        {
            await listenerStop.CancelAsync();
            await listener;
        }
    }

    private async Task GenerateAsync()
    {
        var s = settings.Snapshot();
        if (DatasetCatalog.ListCsvFiles(s.DataFolder).Count > 0 && !Confirm($"I file CSV in '{s.DataFolder}' verranno sostituiti. Continuare?"))
            return;

        var total = s.TickerCount + s.CorruptFiles;
        SafeConsole.WriteLine($"Generazione di {s.TickerCount} titoli x {s.DaysPerTicker} giorni (+{s.CorruptFiles} file malformati) in '{Path.GetFullPath(s.DataFolder)}'. Esc/Q per interrompere.");
        try
        {
            var written = await RunCancellableAsync(ct => generator.GenerateAsync(s,
                n => { if (n % 10 == 0 || n == total) SafeConsole.WriteStatus($"File scritti: {n}/{total}"); }, ct));
            SafeConsole.EndStatus();
            SafeConsole.WriteLine($"Dataset generato: {written} file.", ConsoleColor.Green);
        }
        finally
        {
            SafeConsole.EndStatus();
        }
    }

    private async Task AnalyzeAsync(IAnalysisRunner runner)
    {
        var s = settings.Snapshot();
        var files = DatasetCatalog.ListCsvFiles(s.DataFolder);
        if (files.Count == 0)
        {
            SafeConsole.WriteLine($"Nessun file CSV in '{Path.GetFullPath(s.DataFolder)}'. Genera prima il dataset (voce 1).", ConsoleColor.Yellow);
            return;
        }

        SafeConsole.WriteLine($"Analisi '{runner.Name}' di {files.Count} file | lettori {s.ConcurrentReaders} | consumatori {s.Consumers} | buffer {s.ChannelCapacity} | parallelismo {s.DegreeOfParallelism}");
        var summary = await RunCancellableAsync(ct => runner.RunAsync(files, s, showProgress: true, ct));
        _lastRun = summary;
        ResultPrinter.Print(summary);
    }

    private async Task BenchmarkAsync()
    {
        var s = settings.Snapshot();
        var files = DatasetCatalog.ListCsvFiles(s.DataFolder);
        if (files.Count == 0)
        {
            SafeConsole.WriteLine("Nessun file CSV: genera prima il dataset (voce 1).", ConsoleColor.Yellow);
            return;
        }
#if DEBUG
        SafeConsole.WriteLine("Build Debug: per misure significative avvia con 'dotnet run -c Release'.", ConsoleColor.Yellow);
#endif
        SafeConsole.WriteLine($"Benchmark su {files.Count} file con {s.BenchmarkRepetitions} ripetizioni per modalità. Può richiedere qualche minuto. Esc/Q per interrompere.");
        var report = await RunCancellableAsync(ct => benchmark.RunAsync(files, s, ct));
        _lastBenchmark = report;
        ResultPrinter.Print(report);
    }

    private void ShowLast()
    {
        if (_lastRun is null && _lastBenchmark is null)
        {
            SafeConsole.WriteLine("Nessuna analisi eseguita in questa sessione.", ConsoleColor.Yellow);
            return;
        }
        if (_lastRun is not null)
            ResultPrinter.Print(_lastRun);
        if (_lastBenchmark is not null)
            ResultPrinter.Print(_lastBenchmark);
    }

    private async Task ExportAsync()
    {
        if (_lastRun is null)
        {
            SafeConsole.WriteLine("Nessuna analisi da esportare: esegui prima un'analisi.", ConsoleColor.Yellow);
            return;
        }
        var path = await exporter.ExportAsync(_lastRun, CancellationToken.None);
        SafeConsole.WriteLine($"Risultati salvati in {path}", ConsoleColor.Green);
    }

    private static bool Confirm(string question)
    {
        SafeConsole.Write($"{question} (s/n): ");
        var answer = Console.ReadLine()?.Trim();
        return answer is not null && answer.StartsWith("s", StringComparison.OrdinalIgnoreCase);
    }
}
