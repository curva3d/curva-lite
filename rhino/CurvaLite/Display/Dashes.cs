using Rhino.Display;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Display;

/// <summary>
/// The pieces of a dashed line on the screen. Rhino's own pens drew a full line here, with a pattern in pixels too.
/// </summary>
/// <param name="pattern">A dash and a gap, and then the next ones, in pixels.</param>
internal sealed class Dashes(params double[] pattern)
{
    /// <summary>For what is above a cut.</summary>
    public static readonly Dashes DashDot = new(16, 5, 2, 5);

    /// <summary>For the steps of a stair above its cut.</summary>
    public static readonly Dashes Dashed = new(7, 4);

    private readonly double length = pattern.Sum();

    /// <summary>The dashes of a line that a view from above shows. They are as long on the screen where the line slopes.</summary>
    public IEnumerable<Line> Of(Line line, RhinoViewport view)
    {
        BoundingBox seen = view.GetFrustumBoundingBox();
        (double low, double high) = (Math.Min(line.FromZ, line.ToZ) - 1, Math.Max(line.FromZ, line.ToZ) + 1);
        (seen.Min, seen.Max) = (new(seen.Min.X, seen.Min.Y, low), new(seen.Max.X, seen.Max.Y, high));
        double across = new Vector2d(line.ToX - line.FromX, line.ToY - line.FromY).Length;
        if (!view.GetWorldToScreenScale(line.From, out double pixels) || !(pixels > 0) || !(across > 0)
            || !Intersection.LineBox(line, seen, 0, out Interval part))
        {
            yield break;
        }
        double all = across * pixels;
        // The pattern starts at the start of the line, so it stays in its place when the view moves.
        double first = Math.Floor(Math.Max(0, part.Min) * all / length), end = Math.Min(1, part.Max) * all;
        for (double at = first * length; at < end; at += length)
        {
            double dash = at;
            for (int i = 0; i < pattern.Length && dash < all; i += 2)
            {
                yield return new(line.PointAt(dash / all), line.PointAt(Math.Min(dash + pattern[i], all) / all));
                dash += pattern[i] + pattern[i + 1];
            }
        }
    }
}
