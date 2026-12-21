using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Dwg;

/// <summary>Cuts flat curves and filled shapes at the edge of a detail, which is a rectangle in the flat plane.</summary>
internal static class DwgClip
{
    /// <summary>The parts of a flat curve that lie inside the window. The curve is cut where it crosses the edge.</summary>
    internal static IEnumerable<Curve> Curve(Curve flat, BoundingBox window, double tolerance)
    {
        BoundingBox box = flat.GetBoundingBox(true);
        if (IsInside(box, window))
        {
            return [flat];
        }
        if (!Meets(box, window))
        {
            return [];
        }
        if (flat.TryGetPolyline(out Polyline line))
        {
            return Segments(line, window);
        }
        if (flat.IsLinear(tolerance))
        {
            return Segments(new Polyline([flat.PointAtStart, flat.PointAtEnd]), window);
        }
        using Curve edge = new Rectangle3d(Plane.WorldXY, new Point3d(window.Min.X, window.Min.Y, 0), new Point3d(window.Max.X, window.Max.Y, 0)).ToNurbsCurve();
        CurveIntersections? hits = Intersection.CurveCurve(flat, edge, tolerance, 0.0);
        double[] cuts = hits is null ? [] : [.. hits.Select(h => h.ParameterA).Distinct()];
        Curve[] parts = cuts.Length == 0 ? [flat] : flat.Split(cuts) ?? [flat];
        return parts.Where(part => part.PointAtNormalizedLength(0.5) is { } middle && Contains(window, middle, tolerance));
    }

    /// <summary>
    /// The part of a closed outline that is inside the window. Each side of the window takes away what is outside it; the result
    /// can run along the edge where a hollow shape reaches over it, which a fill does not show.
    /// </summary>
    internal static Polyline? Polygon(Polyline outline, BoundingBox window)
    {
        List<Point3d> points = [.. outline];
        if (points.Count > 1 && points[0].DistanceTo(points[^1]) < 1e-12)
        {
            points.RemoveAt(points.Count - 1);
        }
        foreach (Func<Point3d, double> inside in new Func<Point3d, double>[]
        {
            p => p.X - window.Min.X, p => window.Max.X - p.X, p => p.Y - window.Min.Y, p => window.Max.Y - p.Y,
        })
        {
            points = Side(points, inside);
            if (points.Count < 3)
            {
                return null;
            }
        }
        points.Add(points[0]);
        return new Polyline(points);
    }

    /// <summary>Whether a point is in the window, with a little room for what lies on its edge.</summary>
    internal static bool Contains(BoundingBox window, Point3d at, double tolerance) =>
        at.X >= window.Min.X - tolerance && at.X <= window.Max.X + tolerance && at.Y >= window.Min.Y - tolerance && at.Y <= window.Max.Y + tolerance;

    /// <summary>Whether a box is wholly in the window, so that nothing is cut.</summary>
    internal static bool IsInside(BoundingBox box, BoundingBox window) =>
        box.Min.X >= window.Min.X && box.Max.X <= window.Max.X && box.Min.Y >= window.Min.Y && box.Max.Y <= window.Max.Y;

    /// <summary>Whether a box has any part in the window. Only the flat sizes count.</summary>
    internal static bool Meets(BoundingBox box, BoundingBox window) =>
        box.Max.X >= window.Min.X && box.Min.X <= window.Max.X && box.Max.Y >= window.Min.Y && box.Min.Y <= window.Max.Y;

    /// <summary>The parts of a polyline that lie in the window, each side cut exactly where it crosses the edge.</summary>
    private static List<Curve> Segments(Polyline line, BoundingBox window)
    {
        List<Curve> found = [];
        List<Point3d> run = [];
        for (int i = 0; i + 1 < line.Count; i++)
        {
            if (Segment(line[i], line[i + 1], window, out Point3d from, out Point3d to))
            {
                if (run.Count == 0 || run[^1].DistanceTo(from) > 1e-9)
                {
                    Flush();
                    run.Add(from);
                }
                run.Add(to);
            }
            else
            {
                Flush();
            }
        }
        Flush();
        return found;

        void Flush()
        {
            if (run.Count > 1)
            {
                found.Add(new PolylineCurve(run));
            }
            run = [];
        }
    }

    /// <summary>Liang and Barsky: the part of a straight side that is in the window, if there is one.</summary>
    private static bool Segment(Point3d a, Point3d b, BoundingBox window, out Point3d from, out Point3d to)
    {
        (double first, double last) = (0, 1);
        Vector3d d = b - a;
        double[] p = [-d.X, d.X, -d.Y, d.Y];
        double[] q = [a.X - window.Min.X, window.Max.X - a.X, a.Y - window.Min.Y, window.Max.Y - a.Y];
        for (int i = 0; i < 4; i++)
        {
            if (Math.Abs(p[i]) < 1e-300)
            {
                if (q[i] < 0)
                {
                    (from, to) = (a, b);
                    return false;
                }
                continue;
            }
            double at = q[i] / p[i];
            if (p[i] < 0)
            {
                first = Math.Max(first, at);
            }
            else
            {
                last = Math.Min(last, at);
            }
        }
        (from, to) = (a + (d * first), a + (d * last));
        return first < last;
    }

    private static List<Point3d> Side(List<Point3d> points, Func<Point3d, double> inside)
    {
        List<Point3d> kept = [];
        for (int i = 0; i < points.Count; i++)
        {
            (Point3d now, Point3d before) = (points[i], points[(i + points.Count - 1) % points.Count]);
            (double a, double b) = (inside(before), inside(now));
            if ((a >= 0) != (b >= 0))
            {
                kept.Add(before + ((now - before) * (a / (a - b))));
            }
            if (b >= 0)
            {
                kept.Add(now);
            }
        }
        return kept;
    }
}
