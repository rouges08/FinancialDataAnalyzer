using System.Globalization;

namespace FinancialDataAnalyzer.Models;

/// <summary>
/// Copia IMMUTABILE dei parametri. Ogni esecuzione ne riceve una: se l'utente cambia i
/// parametri dal menu, un'elaborazione già partita non ne viene toccata (nessuno stato
/// mutabile condiviso). Essendo un record, si possono creare varianti con "with".
/// </summary>
public sealed record AppSettingsSnapshot
{
    private static readonly int DefaultCores = Math.Clamp(Environment.ProcessorCount, 1, 64);

    // Dataset
    public int TickerCount { get; init; } = 200;
    public int DaysPerTicker { get; init; } = 2520;
    public int CorruptFiles { get; init; } = 0;
    public int Seed { get; init; } = 42;
    public string DataFolder { get; init; } = "data";

    // Concorrenza
    public int ConcurrentReaders { get; init; } = 4;
    public int Consumers { get; init; } = DefaultCores;
    public int ChannelCapacity { get; init; } = 16;
    public int FileTimeoutMs { get; init; } = 5000;
    public int SimulatedIoDelayMs { get; init; } = 0;
    public int DegreeOfParallelism { get; init; } = DefaultCores;

    // Indicatori
    public int SmaShort { get; init; } = 20;
    public int SmaLong { get; init; } = 50;
    public int EmaPeriod { get; init; } = 20;
    public int RsiPeriod { get; init; } = 14;
    public int VolatilityWindow { get; init; } = 252;
    public int MonteCarloSimulations { get; init; } = 5000;
    public int MonteCarloHorizon { get; init; } = 21;

    // Benchmark
    public int BenchmarkRepetitions { get; init; } = 3;
}

/// <summary>Un parametro modificabile dal menu: etichetta, valore attuale e funzione di modifica validata.</summary>
public sealed class SettingDescriptor(string label, Func<string> getter, Func<string, string?> trySet)
{
    public string Label { get; } = label;
    public string CurrentValue => getter();

    /// <summary>Prova a impostare il valore: restituisce null se valido, altrimenti il messaggio di errore.</summary>
    public string? TrySet(string input) => trySet(input);
}

/// <summary>
/// Contenitore dei parametri usato SOLO dal thread del menu. Non viene mai letto durante
/// un'elaborazione: le elaborazioni ricevono <see cref="Snapshot"/>.
/// </summary>
public sealed class AppSettings
{
    private readonly List<SettingDescriptor> _descriptors = [];

    public AppSettingsSnapshot Current { get; private set; } = new();

    public IReadOnlyList<SettingDescriptor> Descriptors => _descriptors;

    public AppSettings()
    {
        Int("Numero di titoli da generare", 1, 5000, s => s.TickerCount, (s, v) => s with { TickerCount = v });
        Int("Giorni per titolo", 50, 20000, s => s.DaysPerTicker, (s, v) => s with { DaysPerTicker = v });
        Int("File malformati da inserire nel dataset", 0, 50, s => s.CorruptFiles, (s, v) => s with { CorruptFiles = v });
        Int("Seme casuale", 0, int.MaxValue, s => s.Seed, (s, v) => s with { Seed = v });
        _descriptors.Add(new SettingDescriptor(
            "Cartella dati",
            () => Current.DataFolder,
            input =>
            {
                var path = input.Trim();
                if (path.Length == 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                    return "Percorso non valido.";
                Current = Current with { DataFolder = path };
                return null;
            }));
        Int("Lettori concorrenti (SemaphoreSlim)", 1, 64, s => s.ConcurrentReaders, (s, v) => s with { ConcurrentReaders = v });
        Int("Consumatori della pipeline", 1, 64, s => s.Consumers, (s, v) => s with { Consumers = v });
        Int("Capacita del buffer (Channel)", 1, 1024, s => s.ChannelCapacity, (s, v) => s with { ChannelCapacity = v });
        Int("Timeout per file (ms)", 100, 60000, s => s.FileTimeoutMs, (s, v) => s with { FileTimeoutMs = v });
        Int("Latenza I/O simulata per file (ms)", 0, 5000, s => s.SimulatedIoDelayMs, (s, v) => s with { SimulatedIoDelayMs = v });
        Int("Grado di parallelismo (Parallel)", 1, 64, s => s.DegreeOfParallelism, (s, v) => s with { DegreeOfParallelism = v });
        Int("Periodo SMA breve", 2, 250, s => s.SmaShort, (s, v) => s with { SmaShort = v },
            v => v >= Current.SmaLong ? $"Deve essere minore della SMA lunga ({Current.SmaLong})." : null);
        Int("Periodo SMA lunga", 3, 500, s => s.SmaLong, (s, v) => s with { SmaLong = v },
            v => v <= Current.SmaShort ? $"Deve essere maggiore della SMA breve ({Current.SmaShort})." : null);
        Int("Periodo EMA", 2, 250, s => s.EmaPeriod, (s, v) => s with { EmaPeriod = v });
        Int("Periodo RSI", 2, 250, s => s.RsiPeriod, (s, v) => s with { RsiPeriod = v });
        Int("Finestra volatilita (giorni)", 2, 5000, s => s.VolatilityWindow, (s, v) => s with { VolatilityWindow = v });
        Int("Simulazioni Monte Carlo (VaR)", 100, 100000, s => s.MonteCarloSimulations, (s, v) => s with { MonteCarloSimulations = v });
        Int("Orizzonte VaR (giorni)", 1, 252, s => s.MonteCarloHorizon, (s, v) => s with { MonteCarloHorizon = v });
        Int("Ripetizioni del benchmark", 1, 20, s => s.BenchmarkRepetitions, (s, v) => s with { BenchmarkRepetitions = v });
    }

    public AppSettingsSnapshot Snapshot() => Current;

    public void ResetToDefaults() => Current = new AppSettingsSnapshot();

    private void Int(
        string label, int min, int max,
        Func<AppSettingsSnapshot, int> get,
        Func<AppSettingsSnapshot, int, AppSettingsSnapshot> set,
        Func<int, string?>? extraCheck = null)
    {
        _descriptors.Add(new SettingDescriptor(
            $"{label} [{min}-{max}]",
            () => get(Current).ToString(CultureInfo.InvariantCulture),
            input =>
            {
                if (!int.TryParse(input.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                    return "Inserisci un numero intero.";
                if (value < min || value > max)
                    return $"Il valore deve essere compreso tra {min} e {max}.";
                var error = extraCheck?.Invoke(value);
                if (error is not null)
                    return error;
                Current = set(Current, value);
                return null;
            }));
    }
}
