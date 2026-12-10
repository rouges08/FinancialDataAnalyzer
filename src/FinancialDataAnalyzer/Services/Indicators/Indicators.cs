using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Utilities;

namespace FinancialDataAnalyzer.Services.Indicators;

/// <summary>
/// Un indicatore finanziario. Ogni implementazione è una funzione PURA: legge la serie e
/// restituisce un numero, senza stato condiviso modificabile. Per questo lo stesso oggetto
/// può essere usato contemporaneamente da più thread senza alcuna sincronizzazione.
/// Se i dati non bastano per il calcolo, il risultato è NaN.
/// </summary>
public interface IIndicator
{
    string Name { get; }
    double Compute(SeriesData series);
}

/// <summary>Funzioni di supporto condivise dagli indicatori.</summary>
public static class SeriesMath
{
    public static double[] Closes(SeriesData series)
    {
        var closes = new double[series.Bars.Length];
        for (var i = 0; i < closes.Length; i++)
            closes[i] = series.Bars[i].Close;
        return closes;
    }

    /// <summary>Media mobile semplice su tutta la serie (somma scorrevole, O(n)). NaN prima della finestra piena.</summary>
    public static double[] RollingSma(double[] values, int period)
    {
        var result = new double[values.Length];
        double sum = 0;
        for (var i = 0; i < values.Length; i++)
        {
            sum += values[i];
            if (i >= period)
                sum -= values[i - period];
            result[i] = i >= period - 1 ? sum / period : double.NaN;
        }
        return result;
    }

    /// <summary>Rendimenti logaritmici giornalieri ln(C[i]/C[i-1]).</summary>
    public static double[] LogReturns(double[] closes)
    {
        if (closes.Length < 2)
            return [];
        var returns = new double[closes.Length - 1];
        for (var i = 1; i < closes.Length; i++)
            returns[i - 1] = Math.Log(closes[i] / closes[i - 1]);
        return returns;
    }
}

/// <summary>Rendimento totale: (ultima chiusura - prima chiusura) / prima chiusura.</summary>
public sealed class TotalReturn : IIndicator
{
    public string Name => IndicatorNames.TotalReturn;

    public double Compute(SeriesData series)
    {
        var bars = series.Bars;
        if (bars.Length < 2)
            return double.NaN;
        return (bars[^1].Close - bars[0].Close) / bars[0].Close;
    }
}

/// <summary>Ultimo valore della media mobile semplice a <c>period</c> giorni.</summary>
public sealed class SimpleMovingAverage(int period) : IIndicator
{
    public string Name => IndicatorNames.Sma;

    public double Compute(SeriesData series)
    {
        var closes = SeriesMath.Closes(series);
        return closes.Length < period ? double.NaN : SeriesMath.RollingSma(closes, period)[^1];
    }
}

/// <summary>
/// Ultimo valore della media mobile esponenziale: EMA = a*C + (1-a)*EMA_prec con a = 2/(n+1).
/// Il primo valore è la media semplice dei primi n giorni.
/// </summary>
public sealed class ExponentialMovingAverage(int period) : IIndicator
{
    public string Name => IndicatorNames.Ema;

    public double Compute(SeriesData series)
    {
        var bars = series.Bars;
        if (bars.Length < period)
            return double.NaN;
        var alpha = 2.0 / (period + 1);
        double ema = 0;
        for (var i = 0; i < period; i++)
            ema += bars[i].Close;
        ema /= period;
        for (var i = period; i < bars.Length; i++)
            ema = alpha * bars[i].Close + (1 - alpha) * ema;
        return ema;
    }
}

/// <summary>Relative Strength Index secondo Wilder (0-100): misura la forza dei rialzi rispetto ai ribassi.</summary>
public sealed class RelativeStrengthIndex(int period) : IIndicator
{
    public string Name => IndicatorNames.Rsi;

    public double Compute(SeriesData series)
    {
        var bars = series.Bars;
        if (bars.Length <= period)
            return double.NaN;

        // Medie iniziali di rialzi e ribassi sulle prime "period" variazioni.
        double avgGain = 0, avgLoss = 0;
        for (var i = 1; i <= period; i++)
        {
            var change = bars[i].Close - bars[i - 1].Close;
            if (change > 0) avgGain += change; else avgLoss -= change;
        }
        avgGain /= period;
        avgLoss /= period;

        // Smoothing di Wilder per le variazioni successive.
        for (var i = period + 1; i < bars.Length; i++)
        {
            var change = bars[i].Close - bars[i - 1].Close;
            var gain = change > 0 ? change : 0;
            var loss = change < 0 ? -change : 0;
            avgGain = (avgGain * (period - 1) + gain) / period;
            avgLoss = (avgLoss * (period - 1) + loss) / period;
        }

        if (avgLoss == 0)
            return avgGain == 0 ? 50 : 100;
        var rs = avgGain / avgLoss;
        return 100 - 100 / (1 + rs);
    }
}

/// <summary>Volatilità annualizzata: deviazione standard dei rendimenti logaritmici degli ultimi <c>window</c> giorni per radice di 252.</summary>
public sealed class AnnualizedVolatility(int window) : IIndicator
{
    public string Name => IndicatorNames.Volatility;

    public double Compute(SeriesData series)
    {
        var returns = SeriesMath.LogReturns(SeriesMath.Closes(series));
        var count = Math.Min(window, returns.Length);
        if (count < 2)
            return double.NaN;

        var start = returns.Length - count;
        double mean = 0;
        for (var i = start; i < returns.Length; i++)
            mean += returns[i];
        mean /= count;

        double sumSq = 0;
        for (var i = start; i < returns.Length; i++)
            sumSq += (returns[i] - mean) * (returns[i] - mean);

        return Math.Sqrt(sumSq / (count - 1)) * Math.Sqrt(252);
    }
}

/// <summary>Massimo drawdown: la massima perdita percentuale da un picco al minimo successivo (valore positivo).</summary>
public sealed class MaxDrawdown : IIndicator
{
    public string Name => IndicatorNames.MaxDrawdown;

    public double Compute(SeriesData series)
    {
        var bars = series.Bars;
        if (bars.Length < 2)
            return double.NaN;
        var peak = bars[0].Close;
        double maxDrawdown = 0;
        foreach (var bar in bars)
        {
            if (bar.Close > peak)
                peak = bar.Close;
            var drawdown = (peak - bar.Close) / peak;
            if (drawdown > maxDrawdown)
                maxDrawdown = drawdown;
        }
        return maxDrawdown;
    }
}

/// <summary>
/// Ultimo incrocio tra SMA breve e SMA lunga: +1 rialzista (la breve supera la lunga),
/// -1 ribassista (la breve scende sotto la lunga), 0 nessun incrocio nella serie.
/// </summary>
public sealed class MovingAverageCrossover(int shortPeriod, int longPeriod) : IIndicator
{
    public string Name => IndicatorNames.Crossover;

    public double Compute(SeriesData series)
    {
        var closes = SeriesMath.Closes(series);
        if (closes.Length <= longPeriod)
            return double.NaN;

        var shortSma = SeriesMath.RollingSma(closes, shortPeriod);
        var longSma = SeriesMath.RollingSma(closes, longPeriod);
        var signal = 0;
        var previousSign = Math.Sign(shortSma[longPeriod - 1] - longSma[longPeriod - 1]);
        for (var i = longPeriod; i < closes.Length; i++)
        {
            var sign = Math.Sign(shortSma[i] - longSma[i]);
            if (sign != 0 && sign != previousSign)
            {
                if (previousSign != 0)
                    signal = sign; // +1 incrocio al rialzo, -1 al ribasso
                previousSign = sign;
            }
        }
        return signal;
    }
}

/// <summary>
/// Value at Risk al 95% con simulazione Monte Carlo (bootstrap storico): si simulano molti
/// possibili andamenti futuri di <c>horizon</c> giorni ripescando a caso rendimenti passati,
/// e si prende la perdita superata solo nel 5% dei casi. È l'indicatore più pesante per la CPU.
/// Il generatore casuale ha un seme derivato dal ticker: il risultato è identico qualunque sia
/// il thread o l'ordine di esecuzione (requisito per confrontare le modalità).
/// </summary>
public sealed class MonteCarloValueAtRisk(int simulations, int horizon, int seed) : IIndicator
{
    public string Name => IndicatorNames.ValueAtRisk;

    public double Compute(SeriesData series)
    {
        var returns = SeriesMath.LogReturns(SeriesMath.Closes(series));
        if (returns.Length < 2)
            return double.NaN;

        // Random NON è thread-safe: ne creiamo uno locale per ogni chiamata (niente condivisione).
        var random = new Random(unchecked(seed * 31 + StableHash.Compute(series.Ticker)));
        var outcomes = new double[simulations];
        for (var s = 0; s < simulations; s++)
        {
            double cumulative = 0;
            for (var h = 0; h < horizon; h++)
                cumulative += returns[random.Next(returns.Length)];
            outcomes[s] = Math.Exp(cumulative) - 1; // rendimento sull'orizzonte
        }

        Array.Sort(outcomes);
        var index = (int)(0.05 * simulations);
        return -outcomes[index]; // perdita al 5° percentile (positiva = perdita)
    }
}
