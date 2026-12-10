namespace FinancialDataAnalyzer.Utilities;

/// <summary>
/// Contatori di avanzamento condivisi fra tutti i worker.
/// Più task li incrementano contemporaneamente: un normale "_count++" sarebbe una race
/// condition (leggi-modifica-scrivi non atomico, si perderebbero incrementi), quindi si usa
/// Interlocked, che esegue l'incremento come operazione atomica della CPU.
/// Le letture usano Volatile.Read per vedere sempre il valore più recente.
/// </summary>
public sealed class PipelineStats
{
    private int _filesFound;
    private int _filesLoaded;
    private int _filesFailed;
    private int _seriesProcessed;

    public int FilesFound => Volatile.Read(ref _filesFound);
    public int FilesLoaded => Volatile.Read(ref _filesLoaded);
    public int FilesFailed => Volatile.Read(ref _filesFailed);
    public int SeriesProcessed => Volatile.Read(ref _seriesProcessed);

    public void SetFilesFound(int count) => Volatile.Write(ref _filesFound, count);
    public void FileLoaded() => Interlocked.Increment(ref _filesLoaded);
    public void FileFailed() => Interlocked.Increment(ref _filesFailed);
    public void SeriesDone() => Interlocked.Increment(ref _seriesProcessed);
}
