using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.UI;
using FinancialDataAnalyzer.Utilities;

namespace FinancialDataAnalyzer.Runners;

/// <summary>
/// Confronta le tre modalità sullo stesso dataset (RF-09) e la scalabilità della modalità
/// parallela al variare del grado di parallelismo (RF-10).
/// Regole per misure oneste: un giro di riscaldamento non conteggiato (JIT e cache del disco),
/// più ripetizioni mediate, tempi di caricamento e di calcolo separati, e verifica che tutte le
/// modalità producano ESATTAMENTE gli stessi risultati.
/// </summary>
public sealed class BenchmarkRunner(SequentialRunner sequential, PipelineRunner pipeline, ParallelRunner parallel)
{
    public async Task<BenchmarkReport> RunAsync(IReadOnlyList<string> files, AppSettingsSnapshot settings, CancellationToken ct)
    {
        IAnalysisRunner[] runners = [sequential, pipeline, parallel];

        SafeConsole.WriteLine("Riscaldamento (non misurato)...", ConsoleColor.DarkGray);
        foreach (var runner in runners)
            Check(await runner.RunAsync(files, settings, false, ct));

        var measured = new Dictionary<IAnalysisRunner, List<RunSummary>>();
        foreach (var runner in runners)
            measured[runner] = [];

        for (var rep = 1; rep <= settings.BenchmarkRepetitions; rep++)
        {
            foreach (var runner in runners)
            {
                var summary = Check(await runner.RunAsync(files, settings, false, ct));
                measured[runner].Add(summary);
                SafeConsole.WriteLine($"  Ripetizione {rep}/{settings.BenchmarkRepetitions} - {runner.Name,-22} {summary.TotalTime.TotalMilliseconds,10:F1} ms");
            }
        }

        // --- Verifica di correttezza: stessi risultati in tutte le modalità ---
        var reference = measured[sequential][^1];
        var mismatch = ResultComparer.Compare(reference, measured[pipeline][^1])
                       ?? ResultComparer.Compare(reference, measured[parallel][^1]);

        var seqTotal = Average(measured[sequential], s => s.TotalTime.TotalMilliseconds);
        var seqCompute = Average(measured[sequential], s => s.ComputeTime.TotalMilliseconds);

        var entries = new List<BenchmarkEntry>
        {
            Entry(sequential.Name, 1, measured[sequential], seqTotal, seqCompute, overlap: false),
            Entry(pipeline.Name, settings.Consumers, measured[pipeline], seqTotal, seqCompute, overlap: true),
            Entry($"{parallel.Name}", settings.DegreeOfParallelism, measured[parallel], seqTotal, seqCompute, overlap: false),
        };

        // --- Scalabilità della modalità parallela: grado 1, 2, 4, 8, ... fino ai core logici ---
        SafeConsole.WriteLine("Scalabilità della modalità parallela...", ConsoleColor.DarkGray);
        var scaling = new List<BenchmarkEntry>();
        foreach (var degree in Degrees(Environment.ProcessorCount))
        {
            var variant = settings with { DegreeOfParallelism = degree };
            var runs = new List<RunSummary>();
            for (var rep = 0; rep < settings.BenchmarkRepetitions; rep++)
                runs.Add(Check(await parallel.RunAsync(files, variant, false, ct)));
            var entry = Entry("Parallela", degree, runs, seqTotal, seqCompute, overlap: false);
            scaling.Add(entry);
            SafeConsole.WriteLine($"  Grado {degree,2}: calcolo {entry.AvgComputeMs,10:F1} ms");
        }

        long totalBars = reference.Results.Sum(r => (long)r.Bars);
        return new BenchmarkReport(entries, scaling, mismatch is null,
            mismatch ?? $"identici su {reference.Results.Count} titoli e {reference.Errors.Count} file scartati",
            settings.BenchmarkRepetitions, files.Count, totalBars, MachineInfo.Describe(), settings);
    }

    /// <summary>Un'esecuzione interrotta invalida il benchmark: si propaga la cancellazione.</summary>
    private static RunSummary Check(RunSummary summary)
    {
        if (summary.IsPartial)
            throw new OperationCanceledException("benchmark interrotto");
        return summary;
    }

    private static BenchmarkEntry Entry(string mode, int degree, List<RunSummary> runs, double seqTotal, double seqCompute, bool overlap)
    {
        var total = Average(runs, s => s.TotalTime.TotalMilliseconds);
        var load = Average(runs, s => s.LoadTime.TotalMilliseconds);
        // Nella pipeline caricamento e calcolo sono sovrapposti: un "tempo di calcolo" separato non esiste.
        var compute = overlap ? double.NaN : Average(runs, s => s.ComputeTime.TotalMilliseconds);
        var speedupTotal = seqTotal / total;
        var speedupCompute = overlap ? double.NaN : seqCompute / compute;
        var efficiency = (overlap ? speedupTotal : speedupCompute) / degree;
        return new BenchmarkEntry(mode, degree, load, compute, total, speedupTotal, speedupCompute, efficiency);
    }

    private static double Average(List<RunSummary> runs, Func<RunSummary, double> selector) => runs.Average(selector);

    private static IEnumerable<int> Degrees(int cores)
    {
        for (var d = 1; d < cores; d *= 2)
            yield return d;
        yield return cores;
    }
}
