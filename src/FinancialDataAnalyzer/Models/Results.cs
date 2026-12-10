namespace FinancialDataAnalyzer.Models;

/// <summary>Risultato dell'analisi di una serie: è il messaggio che i consumatori inviano all'aggregatore.</summary>
public sealed record AnalysisResult(string Ticker, int Bars, IndicatorSet Indicators, TimeSpan Elapsed);

/// <summary>Categoria di un errore registrato durante l'elaborazione.</summary>
public enum ErrorKind
{
    Format,      // riga o campo non interpretabile
    Validation,  // dati letti ma incoerenti (date non ordinate, prezzi negativi, ...)
    Timeout,     // caricamento oltre il tempo massimo
    IO,          // file non accessibile
    Calculation, // eccezione durante il calcolo degli indicatori
}

/// <summary>Un errore su un singolo file o serie: non interrompe l'elaborazione degli altri.</summary>
public sealed record ProcessingError(string Source, ErrorKind Kind, string Message);

/// <summary>Esito di un'esecuzione completa (o interrotta) di una delle modalità di analisi.</summary>
public sealed record RunSummary
{
    public required string Mode { get; init; }
    public required AppSettingsSnapshot Settings { get; init; }
    public required int FilesFound { get; init; }
    public required int FilesLoaded { get; init; }
    public required IReadOnlyList<AnalysisResult> Results { get; init; }
    public required IReadOnlyList<ProcessingError> Errors { get; init; }

    /// <summary>Tempo di caricamento: fase separata (sequenziale, parallela) oppure istante di fine lettura (pipeline).</summary>
    public required TimeSpan LoadTime { get; init; }

    /// <summary>Tempo di calcolo: fase separata, oppure somma dei tempi dei consumatori nella pipeline.</summary>
    public required TimeSpan ComputeTime { get; init; }

    public required TimeSpan TotalTime { get; init; }

    /// <summary>Vero nella pipeline: caricamento e calcolo avvengono sovrapposti nel tempo.</summary>
    public bool PhasesOverlap { get; init; }

    /// <summary>Vero se l'esecuzione è stata interrotta dall'utente o da un errore grave.</summary>
    public bool IsPartial { get; init; }

    /// <summary>Eccezioni impreviste raccolte dai task (non gli errori attesi sui singoli file).</summary>
    public IReadOnlyList<string> UnexpectedErrors { get; init; } = [];
}

/// <summary>Una riga della tabella del benchmark.</summary>
public sealed record BenchmarkEntry(
    string Mode,
    int Degree,
    double AvgLoadMs,
    double AvgComputeMs,
    double AvgTotalMs,
    double SpeedupTotal,
    double SpeedupCompute,
    double Efficiency);

/// <summary>Esito del confronto tra modalità sequenziale, concorrente e parallela.</summary>
public sealed record BenchmarkReport(
    IReadOnlyList<BenchmarkEntry> Entries,
    IReadOnlyList<BenchmarkEntry> Scaling,
    bool ResultsMatch,
    string MatchDetail,
    int Repetitions,
    int Files,
    long TotalBars,
    string Machine,
    AppSettingsSnapshot Settings);
