using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.UI;

/// <summary>Schermata finale dei risultati (RF-12) e tabella del benchmark (RF-09).</summary>
public static class ResultPrinter
{
    private const int MaxErrorsShown = 20;

    public static void Print(RunSummary s)
    {
        SafeConsole.WriteLine();
        SafeConsole.WriteLine($"=== Risultati - {s.Mode} ===", ConsoleColor.Cyan);
        if (s.IsPartial)
            SafeConsole.WriteLine("ATTENZIONE: esecuzione interrotta, i risultati sono PARZIALI.", ConsoleColor.Yellow);

        var timeouts = s.Errors.Count(e => e.Kind == ErrorKind.Timeout);
        SafeConsole.WriteLine($"File trovati: {s.FilesFound}   caricati: {s.FilesLoaded}   scartati: {s.Errors.Count(e => e.Kind != ErrorKind.Calculation)} (di cui per timeout: {timeouts})   titoli analizzati: {s.Results.Count}");
        if (s.PhasesOverlap)
        {
            SafeConsole.WriteLine($"Tempo totale: {Ms(s.TotalTime)}   fine caricamento a: {Ms(s.LoadTime)}   calcolo cumulato dei consumatori: {Ms(s.ComputeTime)}");
            SafeConsole.WriteLine("(nella pipeline caricamento e calcolo sono sovrapposti)", ConsoleColor.DarkGray);
        }
        else
        {
            SafeConsole.WriteLine($"Tempo totale: {Ms(s.TotalTime)}   caricamento: {Ms(s.LoadTime)}   calcolo: {Ms(s.ComputeTime)}");
        }

        var valid = s.Results.Where(r => double.IsFinite(r.Indicators[IndicatorNames.TotalReturn])).ToList();
        if (valid.Count > 0)
        {
            var byReturn = valid.OrderByDescending(r => r.Indicators[IndicatorNames.TotalReturn]).ThenBy(r => r.Ticker, StringComparer.Ordinal).ToList();
            PrintTable("Migliori 10 per rendimento", byReturn.Take(10), s.Settings);
            PrintTable("Peggiori 10 per rendimento", byReturn.AsEnumerable().Reverse().Take(10), s.Settings);

            var withVol = valid.Where(r => double.IsFinite(r.Indicators[IndicatorNames.Volatility])).ToList();
            if (withVol.Count > 0)
            {
                var mostVolatile = withVol.MaxBy(r => r.Indicators[IndicatorNames.Volatility])!;
                var leastVolatile = withVol.MinBy(r => r.Indicators[IndicatorNames.Volatility])!;
                SafeConsole.WriteLine($"Titolo più volatile: {mostVolatile.Ticker} ({mostVolatile.Indicators[IndicatorNames.Volatility]:P1})   meno volatile: {leastVolatile.Ticker} ({leastVolatile.Indicators[IndicatorNames.Volatility]:P1})");
            }

            var worstDrawdown = valid.MaxBy(r => r.Indicators[IndicatorNames.MaxDrawdown])!;
            SafeConsole.WriteLine($"Drawdown massimo osservato: {worstDrawdown.Indicators[IndicatorNames.MaxDrawdown]:P1} ({worstDrawdown.Ticker})");
            var bullish = valid.Count(r => r.Indicators[IndicatorNames.Crossover] > 0);
            var bearish = valid.Count(r => r.Indicators[IndicatorNames.Crossover] < 0);
            SafeConsole.WriteLine($"Ultimo incrocio SMA {s.Settings.SmaShort}/{s.Settings.SmaLong}: rialzista {bullish}, ribassista {bearish}");
            var avgReturn = valid.Average(r => r.Indicators[IndicatorNames.TotalReturn]);
            var varValues = valid.Select(r => r.Indicators[IndicatorNames.ValueAtRisk]).Where(double.IsFinite).ToList();
            var avgVar = varValues.Count > 0 ? varValues.Average() : double.NaN;
            SafeConsole.WriteLine($"Rendimento medio: {avgReturn:P1}   VaR 95% medio a {s.Settings.MonteCarloHorizon} giorni: {avgVar:P1}");
        }

        PrintErrors(s);
    }

    private static void PrintTable(string title, IEnumerable<AnalysisResult> rows, AppSettingsSnapshot settings)
    {
        SafeConsole.WriteLine();
        SafeConsole.WriteLine(title, ConsoleColor.Green);
        SafeConsole.WriteLine($"{"Ticker",-7}{"Rend.",10}{$"SMA{settings.SmaShort}",11}{$"EMA{settings.EmaPeriod}",11}{$"RSI{settings.RsiPeriod}",8}{"Volat.",9}{"MaxDD",9}{"VaR95",9}{"Incr.",7}");
        foreach (var r in rows)
        {
            var x = r.Indicators;
            var cross = x[IndicatorNames.Crossover] switch { > 0 => "su", < 0 => "giù", _ => "-" };
            SafeConsole.WriteLine(
                $"{r.Ticker,-7}{x[IndicatorNames.TotalReturn],10:P1}{x[IndicatorNames.Sma],11:F2}{x[IndicatorNames.Ema],11:F2}" +
                $"{x[IndicatorNames.Rsi],8:F1}{x[IndicatorNames.Volatility],9:P1}{x[IndicatorNames.MaxDrawdown],9:P1}{x[IndicatorNames.ValueAtRisk],9:P1}{cross,7}");
        }
    }

    private static void PrintErrors(RunSummary s)
    {
        if (s.UnexpectedErrors.Count > 0)
        {
            SafeConsole.WriteLine();
            SafeConsole.WriteLine("Errori imprevisti:", ConsoleColor.Red);
            foreach (var e in s.UnexpectedErrors)
                SafeConsole.WriteLine("  " + e, ConsoleColor.Red);
        }

        if (s.Errors.Count == 0)
            return;
        SafeConsole.WriteLine();
        SafeConsole.WriteLine($"File scartati / errori ({s.Errors.Count}):", ConsoleColor.Yellow);
        foreach (var e in s.Errors.Take(MaxErrorsShown))
            SafeConsole.WriteLine($"  {e.Source,-34} {e.Kind,-11} {e.Message}");
        if (s.Errors.Count > MaxErrorsShown)
            SafeConsole.WriteLine($"  ... e altri {s.Errors.Count - MaxErrorsShown}");
    }

    public static void Print(BenchmarkReport b)
    {
        SafeConsole.WriteLine();
        SafeConsole.WriteLine("=== Confronto delle prestazioni ===", ConsoleColor.Cyan);
        SafeConsole.WriteLine($"Macchina: {b.Machine}");
        SafeConsole.WriteLine($"Dataset: {b.Files} file, {b.TotalBars:N0} barre analizzate | ripetizioni: {b.Repetitions} | lettori: {b.Settings.ConcurrentReaders} | buffer: {b.Settings.ChannelCapacity} | latenza simulata: {b.Settings.SimulatedIoDelayMs} ms | Monte Carlo: {b.Settings.MonteCarloSimulations}");
        SafeConsole.WriteLine();
        PrintEntries(b.Entries);
        SafeConsole.WriteLine();
        SafeConsole.WriteLine("Scalabilità del calcolo parallelo (Parallel.ForEach):", ConsoleColor.Green);
        PrintEntries(b.Scaling);
        SafeConsole.WriteLine();
        SafeConsole.WriteLine(b.ResultsMatch
                ? $"Verifica di correttezza: OK, risultati {b.MatchDetail}."
                : $"Verifica di correttezza: FALLITA - {b.MatchDetail}",
            b.ResultsMatch ? ConsoleColor.Green : ConsoleColor.Red);
        SafeConsole.WriteLine("Speedup = tempo sequenziale / tempo della modalità; efficienza = speedup / grado di parallelismo.", ConsoleColor.DarkGray);
    }

    private static void PrintEntries(IReadOnlyList<BenchmarkEntry> entries)
    {
        SafeConsole.WriteLine($"{"Modalità",-22}{"Grado",6}{"Caric. ms",12}{"Calcolo ms",12}{"Totale ms",12}{"Speedup tot",13}{"Speedup calc",14}{"Efficienza",12}");
        foreach (var e in entries)
        {
            SafeConsole.WriteLine(
                $"{e.Mode,-22}{e.Degree,6}{e.AvgLoadMs,12:F1}{Num(e.AvgComputeMs, "F1"),12}{e.AvgTotalMs,12:F1}" +
                $"{Num(e.SpeedupTotal, "F2") + "x",13}{Num(e.SpeedupCompute, "F2") + (double.IsNaN(e.SpeedupCompute) ? "" : "x"),14}{e.Efficiency,12:P0}");
        }
    }

    private static string Num(double value, string format) => double.IsNaN(value) ? "-" : value.ToString(format);

    private static string Ms(TimeSpan t) => $"{t.TotalMilliseconds:F1} ms";
}
