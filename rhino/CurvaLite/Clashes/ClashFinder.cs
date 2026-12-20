using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Clashes;

/// <summary>One problem that a test found.</summary>
/// <param name="Hard">True for an overlap, false for a gap that is too small.</param>
/// <param name="Value">The overlap volume of a hard clash, or the distance of a soft clash.</param>
/// <param name="A">The object of set A.</param>
/// <param name="B">The object of set B.</param>
/// <param name="Overlap">The part where the two overlap, for a hard clash.</param>
/// <param name="Gap">The shortest line between the two, for a soft clash.</param>
/// <param name="Unchecked">True when the check could not decide whether the two overlap. Such a pair is listed, not dropped.</param>
internal sealed record Clash(bool Hard, double Value, ClashObject A, ClashObject B, Brep[] Overlap, Line Gap, bool Unchecked = false)
{
    /// <summary>For the user: "Hard clash", "Soft clash" or "Could not be checked".</summary>
    public string Kind => Unchecked ? "Could not be checked" : Hard ? "Hard clash" : "Soft clash";
}

/// <summary>
/// The check itself. It compares boxes first, with a search tree; only the pairs whose boxes meet are compared
/// by their solids. It knows nothing of Rhino's document, so it can run on a background thread.
/// </summary>
internal static class ClashFinder
{
    /// <summary>How many starting points are searched from each side.</summary>
    private const int Starts = 6;

    /// <summary>Far enough that a search finds the nearest point of any solid.</summary>
    private const double Far = 1e12;

    /// <summary>Every clash between the objects of set A and set B, for a test. Stops early when the token is cancelled.</summary>
    /// <param name="test">The test. Its settings decide the kinds of clash.</param>
    /// <param name="a">The objects of set A, already filtered.</param>
    /// <param name="b">The objects of set B, already filtered.</param>
    /// <param name="tolerance">The absolute tolerance of the model.</param>
    /// <param name="token">Stops the check when it is cancelled.</param>
    public static List<Clash> Run(ClashTest test, IReadOnlyList<ClashObject> a, IReadOnlyList<ClashObject> b, double tolerance, CancellationToken token)
    {
        List<Clash> found = [];
        if (test.Problem() is not null)
        {
            return found;
        }
        using RTree boxes = new();
        for (int i = 0; i < b.Count; i++)
        {
            boxes.Insert(b[i].Box, i);
        }
        double reach = test.Soft ? test.Clearance : 0;
        HashSet<(Guid, Guid)> seen = [];
        foreach (ClashObject first in a)
        {
            if (token.IsCancellationRequested)
            {
                break;
            }
            BoundingBox search = first.Box;
            search.Inflate(reach + tolerance);
            List<int> candidates = [];
            boxes.Search(search, (_, e) => candidates.Add(e.Id));
            foreach (int index in candidates.Order())
            {
                ClashObject second = b[index];
                if (token.IsCancellationRequested)
                {
                    return found;
                }
                if (second.Id == first.Id || !seen.Add(Key(first.Id, second.Id)))
                {
                    continue;
                }
                if (Pair(test, first, second, tolerance) is { } clash)
                {
                    found.Add(clash);
                }
            }
        }
        return found;
    }

    /// <summary>One unordered pair of objects is listed once, even when both are in both sets.</summary>
    private static (Guid, Guid) Key(Guid x, Guid y) => x.CompareTo(y) <= 0 ? (x, y) : (y, x);

    private static Clash? Pair(ClashTest test, ClashObject a, ClashObject b, double tolerance)
    {
        if (test.Hard)
        {
            Brep[] parts = Overlap(a, b, tolerance, out double volume, out bool undecided);
            if (undecided)
            {
                return new Clash(true, 0, a, b, [], Line.Unset, Unchecked: true);
            }
            if (volume > Math.Max(test.Tolerance, Math.Pow(tolerance, 3)))
            {
                return new Clash(true, volume, a, b, parts, Line.Unset);
            }
        }
        if (test.Soft && Gap(a, b, test.Clearance, tolerance) is { } gap && gap.Length < test.Clearance)
        {
            return new Clash(false, gap.Length, a, b, [], gap);
        }
        return null;
    }

    private static bool Meets(BoundingBox x, BoundingBox y) =>
        x.Min.X <= y.Max.X && y.Min.X <= x.Max.X && x.Min.Y <= y.Max.Y && y.Min.Y <= x.Max.Y && x.Min.Z <= y.Max.Z && y.Min.Z <= x.Max.Z;

    /// <summary>Whether the two boxes overlap by more than the tolerance on every axis. Touching boxes do not.</summary>
    private static bool OverlapsMoreThan(BoundingBox x, BoundingBox y, double tolerance)
    {
        double dx = Math.Min(x.Max.X, y.Max.X) - Math.Max(x.Min.X, y.Min.X);
        double dy = Math.Min(x.Max.Y, y.Max.Y) - Math.Max(x.Min.Y, y.Min.Y);
        double dz = Math.Min(x.Max.Z, y.Max.Z) - Math.Max(x.Min.Z, y.Min.Z);
        return dx > tolerance && dy > tolerance && dz > tolerance;
    }

    /// <summary>
    /// The overlap of two objects and its volume. Touching faces give no volume. When the kernel gives no result for two
    /// boxes that overlap, it tries again with a larger tolerance, then asks whether one solid lies inside the other. If
    /// that still does not decide, the pair is reported as unchecked rather than dropped.
    /// </summary>
    private static Brep[] Overlap(ClashObject a, ClashObject b, double tolerance, out double volume, out bool undecided)
    {
        List<Brep> parts = [];
        volume = 0;
        undecided = false;
        foreach (Brep first in a.Solids.Where(s => s.IsSolid))
        {
            foreach (Brep second in b.Solids.Where(s => s.IsSolid))
            {
                BoundingBox boxA = first.GetBoundingBox(true);
                BoundingBox boxB = second.GetBoundingBox(true);
                if (!Meets(boxA, boxB))
                {
                    continue;
                }
                Brep[] result = Boolean(first, second, tolerance);
                if (result.Length == 0 && OverlapsMoreThan(boxA, boxB, tolerance))
                {
                    result = Boolean(first, second, tolerance * 10);
                    if (result.Length == 0)
                    {
                        if (InsideVolume(first, second, tolerance) is { } inside)
                        {
                            volume += inside;
                        }
                        else
                        {
                            undecided = true;
                        }
                        continue;
                    }
                }
                foreach (Brep part in result)
                {
                    using VolumeMassProperties? mass = VolumeMassProperties.Compute(part);
                    double piece = mass?.Volume ?? 0;
                    if (piece > 0)
                    {
                        volume += piece;
                        parts.Add(part);
                    }
                }
            }
        }
        return [.. parts];
    }

    private static Brep[] Boolean(Brep first, Brep second, double tolerance) =>
        Brep.CreateBooleanIntersection(first, second, tolerance) ?? [];

    /// <summary>
    /// The volume of the smaller solid when one lies inside the other, decided by the centre of each. Null when neither
    /// centre is clearly inside the other.
    /// </summary>
    private static double? InsideVolume(Brep first, Brep second, double tolerance)
    {
        if (Within(first, second, tolerance) is { } inner)
        {
            return inner;
        }
        return Within(second, first, tolerance);
    }

    /// <summary>
    /// The volume of the inner solid when every vertex and its centre lie in the outer solid, or null. Points on the
    /// outer surface count as inside, so a shared face still counts.
    /// </summary>
    private static double? Within(Brep inner, Brep outer, double tolerance)
    {
        using VolumeMassProperties? mass = VolumeMassProperties.Compute(inner);
        if (mass is null || !outer.IsPointInside(mass.Centroid, tolerance, false))
        {
            return null;
        }
        foreach (BrepVertex vertex in inner.Vertices)
        {
            if (!outer.IsPointInside(vertex.Location, tolerance, false))
            {
                return null;
            }
        }
        return mass.Volume;
    }

    /// <summary>
    /// The shortest distance between two objects, if it is below the clearance. An object inside another is at distance
    /// zero. Each pair of solids is searched from several starting points, alternating between the two surfaces.
    /// </summary>
    private static Line? Gap(ClashObject a, ClashObject b, double clearance, double tolerance)
    {
        Line? best = null;
        double shortest = clearance;
        foreach (Brep first in a.Solids)
        {
            foreach (Brep second in b.Solids)
            {
                if (!Meets(Grow(first.GetBoundingBox(true), clearance), second.GetBoundingBox(true)))
                {
                    continue;
                }
                if (Enclosed(first, second, tolerance) is { } point)
                {
                    return new Line(point, point);
                }
                if (Closest(first, second, clearance, tolerance) is { } line && line.Length < shortest)
                {
                    shortest = line.Length;
                    best = line;
                }
            }
        }
        return best;
    }

    /// <summary>The centre of the inner solid, when one solid lies inside the other.</summary>
    private static Point3d? Enclosed(Brep first, Brep second, double tolerance)
    {
        foreach ((Brep inner, Brep outer) in new[] { (first, second), (second, first) })
        {
            if (Within(inner, outer, tolerance) is not null)
            {
                using VolumeMassProperties? mass = VolumeMassProperties.Compute(inner);
                return mass?.Centroid;
            }
        }
        return null;
    }

    /// <summary>Starts from the points of the first solid nearest to the second, and from the second's points nearest to the first.</summary>
    private static Line? Closest(Brep first, Brep second, double clearance, double tolerance)
    {
        Line? best = null;
        double shortest = clearance;
        foreach ((Brep from, Brep to, bool flip) in new[] { (first, second, false), (second, first, true) })
        {
            List<Point3d> starts = Samples(from);
            foreach (Point3d start in starts.OrderBy(p => Distance(p, to, clearance)).Take(Starts))
            {
                Line? line = Refine(start, from, to, clearance, tolerance);
                if (line is { } found && found.Length < shortest)
                {
                    shortest = found.Length;
                    best = flip ? new Line(found.To, found.From) : found;
                }
            }
        }
        return best;
    }

    /// <summary>Moves a point on one surface and then on the other, each to its nearest point, until nothing moves more than the tolerance.</summary>
    private static Line? Refine(Point3d start, Brep from, Brep to, double clearance, double tolerance)
    {
        Point3d p = start;
        if (!to.ClosestPoint(p, out Point3d q, out _, out _, out _, Far, out _))
        {
            return null;
        }
        double last = double.MaxValue;
        for (int step = 0; step < 100; step++)
        {
            if (!from.ClosestPoint(q, out Point3d nextP, out _, out _, out _, Far, out _)
                || !to.ClosestPoint(nextP, out Point3d nextQ, out _, out _, out _, Far, out _))
            {
                break;
            }
            double now = nextP.DistanceTo(nextQ);
            p = nextP;
            q = nextQ;
            bool settled = last - now <= tolerance * 1e-3;
            last = now;
            if (settled)
            {
                break;
            }
        }
        double length = p.DistanceTo(q);
        return length < clearance ? new Line(p, q) : null;
    }

    /// <summary>The distance from a point to the nearest point of a solid, or the clearance when it is farther.</summary>
    private static double Distance(Point3d point, Brep solid, double clearance) =>
        solid.ClosestPoint(point, out Point3d near, out _, out _, out _, clearance, out _) ? point.DistanceTo(near) : clearance;

    private static BoundingBox Grow(BoundingBox box, double by)
    {
        box.Inflate(by);
        return box;
    }

    /// <summary>Points on the surface of a solid: the corners, and points along the mesh, which follow curved faces.</summary>
    private static List<Point3d> Samples(Brep solid)
    {
        List<Point3d> points = [.. solid.Vertices.Select(v => v.Location)];
        foreach (Mesh mesh in Mesh.CreateFromBrep(solid, MeshingParameters.FastRenderMesh) ?? [])
        {
            points.AddRange(mesh.Vertices.ToPoint3dArray());
        }
        return points;
    }
}
