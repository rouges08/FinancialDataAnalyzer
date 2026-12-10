using FinancialDataAnalyzer.Models;

namespace FinancialDataAnalyzer.UI;

/// <summary>Visualizzazione e modifica validata dei parametri (RF-02).</summary>
public static class SettingsEditor
{
    public static void Edit(AppSettings settings)
    {
        while (true)
        {
            SafeConsole.WriteLine();
            SafeConsole.WriteLine("=== Parametri ===", ConsoleColor.Cyan);
            for (var i = 0; i < settings.Descriptors.Count; i++)
            {
                var d = settings.Descriptors[i];
                SafeConsole.WriteLine($"{i + 1,3}. {d.Label,-52} {d.CurrentValue}");
            }
            SafeConsole.Write("Numero del parametro da modificare, R per i valori predefiniti, Invio per tornare al menu: ");
            var choice = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(choice))
                return;
            if (choice.Equals("R", StringComparison.OrdinalIgnoreCase))
            {
                settings.ResetToDefaults();
                SafeConsole.WriteLine("Parametri riportati ai valori predefiniti.", ConsoleColor.Green);
                continue;
            }
            if (!int.TryParse(choice, out var index) || index < 1 || index > settings.Descriptors.Count)
            {
                SafeConsole.WriteLine("Scelta non valida.", ConsoleColor.Yellow);
                continue;
            }

            var descriptor = settings.Descriptors[index - 1];
            SafeConsole.Write($"Nuovo valore per \"{descriptor.Label}\" (attuale {descriptor.CurrentValue}): ");
            var input = Console.ReadLine() ?? "";
            var error = descriptor.TrySet(input);
            if (error is null)
                SafeConsole.WriteLine("Valore aggiornato.", ConsoleColor.Green);
            else
                SafeConsole.WriteLine($"Valore non accettato: {error} Il parametro resta {descriptor.CurrentValue}.", ConsoleColor.Yellow);
        }
    }
}
