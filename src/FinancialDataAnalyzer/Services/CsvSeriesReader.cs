using System.Globalization;
using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.Services;

/// <summary>
/// Legge un file CSV e lo trasforma in <see cref="SeriesData"/>.
/// Non decide nulla sulla concorrenza (quanti file insieme, timeout): lo decide il chiamante.
/// I numeri sono sempre letti con InvariantCulture: con la cultura italiana "10.5" verrebbe
/// interpretato male, perché il separatore decimale sarebbe la virgola.
/// </summary>
public sealed class CsvSeriesReader
{
    private const int BufferSize = 64 * 1024;

    /// <summary>Lettura asincrona: mentre il disco lavora il thread torna al pool.</summary>
    public async Task<SeriesData> ReadAsync(string path, int simulatedDelayMs, CancellationToken ct)
    {
        if (simulatedDelayMs > 0)
            await Task.Delay(simulatedDelayMs, ct); // simula uno storage lento (es. disco di rete)

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(stream);

        var header = await reader.ReadLineAsync(ct);
        CheckHeader(header);

        var bars = new List<PriceBar>(1024);
        var lineNumber = 1;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            lineNumber++;
            if (line.Length == 0)
                continue;
            bars.Add(ParseLine(line, lineNumber));
        }
        return new SeriesData(Path.GetFileNameWithoutExtension(path), path, bars.ToArray());
    }

    /// <summary>Lettura sincrona, usata solo dalla modalità sequenziale di riferimento.</summary>
    public SeriesData Read(string path, int simulatedDelayMs)
    {
        if (simulatedDelayMs > 0)
            Thread.Sleep(simulatedDelayMs);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            BufferSize, FileOptions.SequentialScan);
        using var reader = new StreamReader(stream);

        CheckHeader(reader.ReadLine());

        var bars = new List<PriceBar>(1024);
        var lineNumber = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (line.Length == 0)
                continue;
            bars.Add(ParseLine(line, lineNumber));
        }
        return new SeriesData(Path.GetFileNameWithoutExtension(path), path, bars.ToArray());
    }

    private static void CheckHeader(string? header)
    {
        if (header is null)
            throw new FormatException("file vuoto");
        if (!header.StartsWith("Date,", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("intestazione non valida (attesa: " + DatasetGenerator.CsvHeader + ")");
    }

    /// <summary>Interpreta una riga "data,open,high,low,close,volume".</summary>
    public static PriceBar ParseLine(string line, int lineNumber)
    {
        var parts = line.Split(',');
        if (parts.Length != 6)
            throw new FormatException($"riga {lineNumber}: attesi 6 campi, trovati {parts.Length}");

        if (!DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new FormatException($"riga {lineNumber}: data non valida '{parts[0]}'");

        return new PriceBar(
            date,
            ParseDouble(parts[1], lineNumber, "Open"),
            ParseDouble(parts[2], lineNumber, "High"),
            ParseDouble(parts[3], lineNumber, "Low"),
            ParseDouble(parts[4], lineNumber, "Close"),
            long.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var volume)
                ? volume
                : throw new FormatException($"riga {lineNumber}: volume non valido '{parts[5]}'"));
    }

    private static double ParseDouble(string text, int lineNumber, string field) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"riga {lineNumber}: {field} non valido '{text}'");
}
