namespace FinancialDataAnalyzer.UI;

/// <summary>
/// Unico punto da cui il programma scrive sulla console.
/// La console è una risorsa condivisa: se il ProgressReporter e il thread principale
/// scrivessero insieme, righe e colori si mescolerebbero. Ogni scrittura è quindi una
/// sezione critica protetta dallo stesso lock. Regole: sezione breve, sincrona, mai un
/// await dentro il lock, mai un altro lock acquisito qui dentro (niente deadlock).
/// </summary>
public static class SafeConsole
{
    private static readonly Lock Gate = new();
    private static bool _statusLineOpen;

    public static void WriteLine(string text = "", ConsoleColor? color = null)
    {
        lock (Gate)
        {
            CloseStatusLine();
            WriteColored(text + Environment.NewLine, color);
        }
    }

    public static void Write(string text, ConsoleColor? color = null)
    {
        lock (Gate)
        {
            CloseStatusLine();
            WriteColored(text, color);
        }
    }

    /// <summary>Riscrive la stessa riga (avanzamento) senza andare a capo.</summary>
    public static void WriteStatus(string text)
    {
        lock (Gate)
        {
            var width = Math.Max(20, SafeWidth() - 1);
            var line = text.Length > width ? text[..width] : text.PadRight(width);
            Console.Write("\r" + line);
            _statusLineOpen = true;
        }
    }

    /// <summary>Chiude la riga di avanzamento, se aperta, andando a capo.</summary>
    public static void EndStatus()
    {
        lock (Gate)
        {
            CloseStatusLine();
        }
    }

    // Da chiamare solo con il lock già acquisito.
    private static void CloseStatusLine()
    {
        if (!_statusLineOpen)
            return;
        Console.WriteLine();
        _statusLineOpen = false;
    }

    private static void WriteColored(string text, ConsoleColor? color)
    {
        if (color is null)
        {
            Console.Write(text);
            return;
        }
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = color.Value;
        Console.Write(text);
        Console.ForegroundColor = previous;
    }

    private static int SafeWidth()
    {
        try
        {
            return Console.IsOutputRedirected ? 120 : Console.WindowWidth;
        }
        catch (IOException)
        {
            return 120;
        }
    }
}
