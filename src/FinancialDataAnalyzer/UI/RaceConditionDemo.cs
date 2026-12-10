using System.Diagnostics;

namespace FinancialDataAnalyzer.UI;

/// <summary>
/// Esperimento didattico: perché nella pipeline i contatori usano Interlocked.
/// Più task incrementano lo stesso contatore N volte ciascuno, in tre modi:
/// 1) "count++" normale: race condition, il totale finale è quasi sempre MINORE del previsto;
/// 2) lock: corretto ma lento, perché i thread si mettono in fila;
/// 3) Interlocked.Increment: corretto e più veloce del lock (istruzione atomica della CPU).
/// </summary>
public static class RaceConditionDemo
{
    private const int Increments = 2_000_000;

    public static void Run()
    {
        var workers = Environment.ProcessorCount;
        var expected = (long)workers * Increments;
        SafeConsole.WriteLine();
        SafeConsole.WriteLine($"=== Race condition: {workers} task x {Increments:N0} incrementi = {expected:N0} attesi ===", ConsoleColor.Cyan);

        Measure("count++ (non atomico)", workers, expected, () =>
        {
            long count = 0;
            Parallel.For(0, workers, _ =>
            {
                for (var i = 0; i < Increments; i++)
                    count++; // leggi - somma - scrivi: due thread possono leggere lo stesso valore
            });
            return count;
        });

        Measure("lock", workers, expected, () =>
        {
            long count = 0;
            var gate = new Lock();
            Parallel.For(0, workers, _ =>
            {
                for (var i = 0; i < Increments; i++)
                    lock (gate) count++;
            });
            return count;
        });

        Measure("Interlocked.Increment", workers, expected, () =>
        {
            long count = 0;
            Parallel.For(0, workers, _ =>
            {
                for (var i = 0; i < Increments; i++)
                    Interlocked.Increment(ref count);
            });
            return count;
        });
    }

    private static void Measure(string label, int workers, long expected, Func<long> body)
    {
        var watch = Stopwatch.StartNew();
        var result = body();
        watch.Stop();
        var lost = expected - result;
        SafeConsole.WriteLine(
            $"  {label,-24} totale {result,15:N0}  persi {lost,13:N0}  tempo {watch.ElapsedMilliseconds,6} ms",
            lost == 0 ? ConsoleColor.Green : ConsoleColor.Red);
    }
}
