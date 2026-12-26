using System;

/// <summary>
/// Lyde til de fjender, som der ikke ligger lydfiler til: uglen, hjerne-aegget,
/// dinoen og flodhjoerningen. Regnes ud, naar banen starter. Giver tal mellem -1 og 1.
/// </summary>
public static class SwarmSynth
{
    public const int Rate = 44100;

    public static float[] Make(string what)
    {
        switch (what)
        {
            case "hoot": return Hoot();
            case "egg": return Egg();
            case "roar": return Roar(1.3f, 95f, 58f);
            case "grunt": return Roar(0.45f, 120f, 80f);
            case "horn": return Horn();
            default: return null;
        }
    }

    /// "Uh-huuu"
    static float[] Hoot()
    {
        var d = new float[(int)(Rate * 1.0)];
        Note(d, 0.00, 0.20, 400, 380);
        Note(d, 0.32, 0.60, 420, 340);
        return d;
    }

    static void Note(float[] d, double at, double seconds, double from, double to)
    {
        int start = (int)(at * Rate), n = (int)(seconds * Rate);
        double phase = 0;
        for (int i = 0; i < n && start + i < d.Length; i++)
        {
            double k = i / (double)n, t = i / (double)Rate;
            double f = from + (to - from) * k + 5 * Math.Sin(2 * Math.PI * 6 * t);
            phase += 2 * Math.PI * f / Rate;
            double soft = Math.Min(1, t / 0.04) * Math.Min(1, (1 - k) / 0.35);
            d[start + i] += (float)((Math.Sin(phase) + 0.25 * Math.Sin(2 * phase) + 0.08 * Math.Sin(3 * phase)) * 0.45 * soft);
        }
    }

    /// En vaad, bobletagtig summen
    static float[] Egg()
    {
        int n = (int)(Rate * 0.8);
        var d = new float[n];
        double phase = 0, ring = 0;
        for (int i = 0; i < n; i++)
        {
            double k = i / (double)n, t = i / (double)Rate;
            double f = 260 + 140 * Math.Sin(2 * Math.PI * 9 * t) + 180 * k;
            phase += 2 * Math.PI * f / Rate;
            ring += 2 * Math.PI * 61 / Rate;
            double soft = Math.Min(1, t / 0.03) * Math.Min(1, (1 - k) / 0.3);
            d[i] = (float)(Math.Sin(phase) * (0.6 + 0.4 * Math.Sin(ring)) * 0.4 * soft);
        }
        return d;
    }

    /// Dybt broel: en ru tone med stoej, der ryster
    static float[] Roar(float seconds, float from, float to)
    {
        int n = (int)(Rate * seconds);
        var d = new float[n];
        var rnd = new Random(5);
        double phase = 0, low = 0, low2 = 0, noise = 0;
        for (int i = 0; i < n; i++)
        {
            double k = i / (double)n, t = i / (double)Rate;
            double f = from + (to - from) * k + 25 * Math.Sin(Math.PI * Math.Min(1, k * 2.5));
            f *= 1 + 0.05 * Math.Sin(2 * Math.PI * 23 * t);
            phase += f / Rate;
            double saw = 2 * (phase - Math.Floor(phase)) - 1;
            noise += ((rnd.NextDouble() * 2 - 1) - noise) * 0.25;
            double growl = 0.65 + 0.35 * Math.Sin(2 * Math.PI * 31 * t);
            double open = 0.05 + 0.10 * Math.Sin(Math.PI * Math.Min(1, k * 1.4));   // munden aabner og lukker
            low += ((saw * growl + noise * 1.3) - low) * open;
            low2 += (low - low2) * Math.Min(1, open * 2.5);
            double soft = Math.Min(1, t / 0.05) * Math.Min(1, (1 - k) / 0.4);
            d[i] = (float)Math.Tanh(low2 * 2.2 * soft) * 0.8f;
        }
        return d;
    }

    /// Krigshorn til en ny boelge
    static float[] Horn()
    {
        int n = (int)(Rate * 1.9);
        var d = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double k = i / (double)n, t = i / (double)Rate;
            double f = 110 * (1 - 0.06 * Math.Exp(-t * 9)) + 0.8 * Math.Sin(2 * Math.PI * 5 * t);
            phase += 2 * Math.PI * f / Rate;
            double swell = Math.Min(1, t / 0.25), s = 0;
            for (int h = 1; h <= 9; h++) s += Math.Sin(h * phase) / Math.Pow(h, 1.9 - 0.9 * swell);
            d[i] = (float)Math.Tanh(s * 0.55 * swell * Math.Min(1, (1 - k) / 0.3)) * 0.7f;
        }
        return d;
    }
}
