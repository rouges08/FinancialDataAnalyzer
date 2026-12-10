using System.Runtime.InteropServices;

namespace FinancialDataAnalyzer.Utilities;

/// <summary>Hash di stringa STABILE (FNV-1a a 32 bit).</summary>
/// <remarks>
/// string.GetHashCode() in .NET è volutamente diverso a ogni avvio del programma, quindi non
/// va bene per derivare semi casuali ripetibili. Questo hash dà sempre lo stesso valore.
/// </remarks>
public static class StableHash
{
    public static int Compute(string text)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (var c in text)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return (int)hash;
        }
    }
}

/// <summary>Descrizione della macchina da riportare insieme ai benchmark.</summary>
public static class MachineInfo
{
    public static string Describe()
    {
#if DEBUG
        const string build = "Debug (ATTENZIONE: misure non significative, usare -c Release)";
#else
        const string build = "Release";
#endif
        return $"{RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}, " +
               $"{Environment.ProcessorCount} core logici, {RuntimeInformation.FrameworkDescription}, build {build}";
    }
}

/// <summary>Elenco dei file del dataset.</summary>
public static class DatasetCatalog
{
    /// <summary>File .csv della cartella, in ordine alfabetico (ordinamento stabile = esecuzioni confrontabili).</summary>
    public static IReadOnlyList<string> ListCsvFiles(string folder)
    {
        if (!Directory.Exists(folder))
            return [];
        var files = Directory.GetFiles(folder, "*.csv");
        Array.Sort(files, StringComparer.Ordinal);
        return files;
    }
}
