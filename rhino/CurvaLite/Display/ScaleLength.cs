namespace CurvaLite.Display;

/// <summary>The round length of the scale symbol: the one that fits the zoom best.</summary>
internal static class ScaleLength
{
    /// <summary>
    /// The longest round length (1, 2 or 5 times a power of ten, in model units) that is no longer than the target on screen.
    /// </summary>
    /// <param name="pixelsPerUnit">Screen pixels for one model unit. Zero or less gives zero.</param>
    /// <param name="targetPixels">The longest the symbol may be on screen.</param>
    public static double Round(double pixelsPerUnit, double targetPixels)
    {
        if (!(pixelsPerUnit > 0) || !(targetPixels > 0) || double.IsInfinity(pixelsPerUnit))
        {
            return 0;
        }
        double want = targetPixels / pixelsPerUnit;
        int power = (int)Math.Floor(Math.Log10(want));
        double best = Math.Pow(10, power);
        for (int k = power - 1; k <= power + 1; k++)
        {
            foreach (double step in new[] { 1.0, 2.0, 5.0 })
            {
                double candidate = step * Math.Pow(10, k);
                if (candidate <= want && candidate > best)
                {
                    best = candidate;
                }
            }
        }
        return best;
    }
}
