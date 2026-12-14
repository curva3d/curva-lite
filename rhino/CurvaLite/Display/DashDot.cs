using Rhino.Display;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Display;

/// <summary>
/// The pieces of a dash-dot line on the screen. Rhino's own pens drew a full line here, with a pattern in pixels too.
/// </summary>
internal static class DashDot
{
    /// <summary>A dash, a gap, a dot and a gap, in pixels.</summary>
    private static readonly double[] Pattern = [16, 5, 2, 5];

    private static readonly double Length = Pattern.Sum();

    /// <summary>The dashes and dots of a level line that a view from above shows.</summary>
    public static IEnumerable<Line> Of(Line line, RhinoViewport view)
    {
        BoundingBox seen = view.GetFrustumBoundingBox();
        (seen.Min, seen.Max) = (new(seen.Min.X, seen.Min.Y, line.FromZ - 1), new(seen.Max.X, seen.Max.Y, line.FromZ + 1));
        if (!view.GetWorldToScreenScale(line.From, out double pixels) || !(pixels > 0) || !(line.Length > 0)
            || !Intersection.LineBox(line, seen, 0, out Interval part))
        {
            yield break;
        }
        double all = line.Length * pixels;
        // The pattern starts at the start of the line, so it stays in its place when the view moves.
        double first = Math.Floor(Math.Max(0, part.Min) * all / Length), end = Math.Min(1, part.Max) * all;
        for (double at = first * Length; at < end; at += Length)
        {
            double dot = at + Pattern[0] + Pattern[1];
            yield return Between(at, at + Pattern[0]);
            if (dot < all)
            {
                yield return Between(dot, dot + Pattern[2]);
            }
        }

        Line Between(double from, double to) => new(line.PointAt(from / all), line.PointAt(Math.Min(to, all) / all));
    }
}
