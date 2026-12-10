using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.Services.Indicators;

namespace FinancialDataAnalyzer.UI;

/// <summary>
/// Autoverifica (RNF-09): controlla indicatori, validatore e parser su serie piccole costruite
/// a mano, di cui il risultato esatto è calcolabile su carta. Non richiede librerie di test esterne.
/// </summary>
public static class SelfCheck
{
    public static void Run()
    {
        SafeConsole.WriteLine();
        SafeConsole.WriteLine("=== Autoverifica degli indicatori ===", ConsoleColor.Cyan);
        var passed = 0;
        var failed = 0;

        void Expect(string name, double actual, double expected, double tolerance = 1e-9)
        {
            var ok = Math.Abs(actual - expected) <= tolerance || (double.IsNaN(actual) && double.IsNaN(expected));
            if (ok) passed++; else failed++;
            SafeConsole.WriteLine($"  [{(ok ? " OK " : "FAIL")}] {name}: atteso {expected}, ottenuto {actual}",
                ok ? ConsoleColor.Green : ConsoleColor.Red);
        }

        void ExpectTrue(string name, bool condition)
        {
            if (condition) passed++; else failed++;
            SafeConsole.WriteLine($"  [{(condition ? " OK " : "FAIL")}] {name}", condition ? ConsoleColor.Green : ConsoleColor.Red);
        }

        var rising = Series(10, 11, 12, 13, 14);
        Expect("Rendimento di 10->14", new TotalReturn().Compute(rising), 0.4);
        Expect("SMA(3) di 10..14 = (12+13+14)/3", new SimpleMovingAverage(3).Compute(rising), 13);
        Expect("SMA(6) con 5 dati = NaN", new SimpleMovingAverage(6).Compute(rising), double.NaN);
        Expect("EMA(3) di 1..5 (seme 2, a=0,5)", new ExponentialMovingAverage(3).Compute(Series(1, 2, 3, 4, 5)), 4);
        Expect("RSI(2) solo rialzi = 100", new RelativeStrengthIndex(2).Compute(Series(1, 2, 3)), 100);
        Expect("RSI(2) solo ribassi = 0", new RelativeStrengthIndex(2).Compute(Series(3, 2, 1)), 0);
        Expect("Volatilità di prezzi costanti = 0", new AnnualizedVolatility(10).Compute(Series(5, 5, 5, 5, 5)), 0);
        Expect("Max drawdown 100,120,90,95,130 = 30/120", new MaxDrawdown().Compute(Series(100, 120, 90, 95, 130)), 0.25);
        Expect("Max drawdown serie crescente = 0", new MaxDrawdown().Compute(rising), 0);
        Expect("Incrocio SMA2/SMA3 al rialzo = +1", new MovingAverageCrossover(2, 3).Compute(Series(5, 4, 3, 2, 3, 4, 5)), 1);
        Expect("Incrocio SMA2/SMA3 al ribasso = -1", new MovingAverageCrossover(2, 3).Compute(Series(1, 2, 3, 4, 3, 2, 1)), -1);

        var var1 = new MonteCarloValueAtRisk(2000, 10, 42).Compute(Series(100, 101, 99, 102, 98, 103, 97, 104));
        var var2 = new MonteCarloValueAtRisk(2000, 10, 42).Compute(Series(100, 101, 99, 102, 98, 103, 97, 104));
        ExpectTrue("VaR Monte Carlo deterministico (stesso seme => stesso valore)", var1.Equals(var2));
        ExpectTrue("VaR Monte Carlo finito e positivo su serie oscillante", double.IsFinite(var1) && var1 > 0);

        var validator = new SeriesValidator();
        ExpectTrue("Validatore accetta una serie corretta", validator.Validate(rising) is null);
        var badHighLow = new SeriesData("BAD", "bad.csv",
        [
            new PriceBar(new DateOnly(2020, 1, 2), 10, 11, 9, 10, 100),
            new PriceBar(new DateOnly(2020, 1, 3), 10, 9, 10.5, 10, 100),
        ]);
        ExpectTrue("Validatore rifiuta High < Low", validator.Validate(badHighLow) is not null);
        var unordered = new SeriesData("BAD", "bad.csv", [rising.Bars[1], rising.Bars[0]]);
        ExpectTrue("Validatore rifiuta date non crescenti", validator.Validate(unordered) is not null);

        ExpectTrue("Parser rifiuta un numero non valido", Throws(() => CsvSeriesReader.ParseLine("2020-01-02,1,abc,1,1,1", 2)));
        ExpectTrue("Parser rifiuta una riga con 5 campi", Throws(() => CsvSeriesReader.ParseLine("2020-01-02,1,1,1,1", 2)));
        ExpectTrue("Parser legge il punto decimale con qualunque cultura",
            CsvSeriesReader.ParseLine("2020-01-02,10.5,11.25,10,11,500", 2).High.Equals(11.25));

        SafeConsole.WriteLine();
        SafeConsole.WriteLine($"Verifiche superate: {passed}, fallite: {failed}", failed == 0 ? ConsoleColor.Green : ConsoleColor.Red);
    }

    /// <summary>Costruisce una serie di prova con i prezzi di chiusura dati (giorni consecutivi).</summary>
    private static SeriesData Series(params double[] closes)
    {
        var bars = new PriceBar[closes.Length];
        var date = new DateOnly(2020, 1, 1);
        for (var i = 0; i < closes.Length; i++)
            bars[i] = new PriceBar(date.AddDays(i), closes[i], closes[i], closes[i], closes[i], 1000);
        return new SeriesData("TEST", "test.csv", bars);
    }

    private static bool Throws(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch (FormatException)
        {
            return true;
        }
    }
}
