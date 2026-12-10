using System.Globalization;
using System.Text;
using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Services;

/// <summary>
/// Genera il dataset simulato: un file CSV per titolo con prezzi giornalieri secondo il
/// moto browniano geometrico (RF-03), più eventuali file volutamente difettosi (RF-04).
/// </summary>
public sealed class DatasetGenerator
{
    public const string CsvHeader = "Date,Open,High,Low,Close,Volume";
    private const double TradingDaysPerYear = 252.0;
    private static readonly DateOnly FirstDay = new(2015, 1, 2);

    /// <summary>Genera il dataset e restituisce il numero di file scritti.</summary>
    public async Task<int> GenerateAsync(AppSettingsSnapshot settings, Action<int>? onFileWritten, CancellationToken ct)
    {
        Directory.CreateDirectory(settings.DataFolder);
        foreach (var old in Directory.EnumerateFiles(settings.DataFolder, "*.csv"))
            File.Delete(old);

        var written = 0;
        for (var i = 0; i < settings.TickerCount; i++)
        {
            ct.ThrowIfCancellationRequested();
            var ticker = TickerName(i);
            // Seme diverso per ogni titolo ma derivato da quello globale: stesso seme => stessi file.
            // (Non si usa HashCode.Combine perché in .NET cambia a ogni avvio del programma.)
            var random = new Random(unchecked(settings.Seed * 1_000_003 + i));
            var content = BuildSeries(random, settings.DaysPerTicker);
            await File.WriteAllTextAsync(Path.Combine(settings.DataFolder, ticker + ".csv"), content, ct);
            onFileWritten?.Invoke(++written);
        }

        for (var j = 0; j < settings.CorruptFiles; j++)
        {
            ct.ThrowIfCancellationRequested();
            var (name, content) = BuildCorruptFile(j);
            await File.WriteAllTextAsync(Path.Combine(settings.DataFolder, name), content, ct);
            onFileWritten?.Invoke(++written);
        }

        return written;
    }

    /// <summary>Nome del titolo dall'indice: 0 -> AAAA, 1 -> AAAB, ... (4 lettere, base 26).</summary>
    public static string TickerName(int index)
    {
        Span<char> letters = stackalloc char[4];
        for (var pos = 3; pos >= 0; pos--)
        {
            letters[pos] = (char)('A' + index % 26);
            index /= 26;
        }
        return new string(letters);
    }

    private static string BuildSeries(Random random, int days)
    {
        // Parametri propri del titolo: rendimento atteso annuo (drift) e volatilità annua.
        var drift = -0.05 + random.NextDouble() * 0.20;      // tra -5% e +15%
        var sigma = 0.15 + random.NextDouble() * 0.45;       // tra 15% e 60%
        var price = 10 + random.NextDouble() * 490;          // prezzo iniziale tra 10 e 500
        const double dt = 1.0 / TradingDaysPerYear;
        var driftPerDay = (drift - sigma * sigma / 2) * dt;
        var sigmaPerDay = sigma * Math.Sqrt(dt);

        var sb = new StringBuilder(days * 60);
        sb.AppendLine(CsvHeader);
        var date = FirstDay;
        for (var d = 0; d < days; d++)
        {
            var open = price * Math.Exp(0.002 * Gaussian(random));
            var close = price * Math.Exp(driftPerDay + sigmaPerDay * Gaussian(random));
            var high = Math.Max(open, close) * (1 + Math.Abs(Gaussian(random)) * 0.01);
            var low = Math.Min(open, close) * (1 - Math.Min(0.5, Math.Abs(Gaussian(random)) * 0.01));
            var volume = 50_000 + (long)(random.NextDouble() * 5_000_000);

            sb.Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
              .Append(open.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
              .Append(high.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
              .Append(low.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
              .Append(close.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
              .Append(volume.ToString(CultureInfo.InvariantCulture)).AppendLine();

            price = close;
            date = NextTradingDay(date);
        }
        return sb.ToString();
    }

    /// <summary>Numero casuale con distribuzione normale standard (trasformazione di Box-Muller).</summary>
    private static double Gaussian(Random random)
    {
        var u1 = 1.0 - random.NextDouble(); // in (0,1], evita log(0)
        var u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    private static DateOnly NextTradingDay(DateOnly date)
    {
        do
        {
            date = date.AddDays(1);
        } while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        return date;
    }

    /// <summary>File difettosi a rotazione, per verificare la gestione degli errori (RF-04).</summary>
    private static (string Name, string Content) BuildCorruptFile(int index)
    {
        var name = $"ZBAD{index + 1:D2}";
        var good1 = "2020-01-02,10.0000,10.5000,9.8000,10.2000,1000";
        var good2 = "2020-01-03,10.2000,10.6000,10.0000,10.4000,1200";
        return (index % 7) switch
        {
            0 => ($"{name}_vuoto.csv", ""),
            1 => ($"{name}_solo_intestazione.csv", CsvHeader + "\n"),
            2 => ($"{name}_campo_mancante.csv", $"{CsvHeader}\n{good1}\n2020-01-03,10.2000,10.6000,10.0000,1200\n"),
            3 => ($"{name}_numero_non_valido.csv", $"{CsvHeader}\n{good1}\n2020-01-03,10.2000,abc,10.0000,10.4000,1200\n"),
            4 => ($"{name}_date_disordinate.csv", $"{CsvHeader}\n{good2}\n{good1}\n"),
            5 => ($"{name}_prezzo_negativo.csv", $"{CsvHeader}\n{good1}\n2020-01-03,10.2000,10.6000,10.0000,-4.0000,1200\n"),
            _ => ($"{name}_high_minore_low.csv", $"{CsvHeader}\n{good1}\n2020-01-03,10.2000,9.0000,10.0000,10.4000,1200\n"),
        };
    }
}
