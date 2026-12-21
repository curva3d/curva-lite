using System.Text.Json;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Turns the core's description of a solid into a Rhino solid: extrusions, joined or cut from each other.
/// The shape is the core's; this only builds it.
/// </summary>
internal static class SolidBuilder
{
    /// <summary>How exactly solids are joined and cut, in metres. The core's points are exact to about
    /// 0.00001 mm, and a file's own tolerance can be too coarse for a 10 mm door part.</summary>
    private const double Exactness = 1e-5;

    /// <summary>The solids of a shape, in the document's unit. No solids for a shape that is empty.</summary>
    /// <exception cref="InvalidOperationException">Rhino could not build it.</exception>
    public static List<Brep> Build(JsonElement body, double scale) => body.GetProperty("kind").GetString() switch
    {
        "extrusion" => [Extrude(body, scale)],
        "union" => Join([.. body.GetProperty("of").EnumerateArray().SelectMany(b => Build(b, scale))], scale),
        "difference" => Cut(
            Build(body.GetProperty("from"), scale),
            [.. body.GetProperty("minus").EnumerateArray().SelectMany(b => Build(b, scale))],
            scale),
        string kind => throw new InvalidOperationException($"Curva Lite does not know the solid “{kind}”."),
        null => throw new InvalidOperationException("A solid has no kind."),
    };

    private static Brep Extrude(JsonElement body, double scale)
    {
        double[] d = body.GetProperty("direction").Deserialize<double[]>()!;
        Vector3d direction = new Vector3d(d[0], d[1], d[2]) * scale;
        Curve outer = Loop(body.GetProperty("outer"), scale);
        Curve[] holes = [.. body.GetProperty("holes").EnumerateArray().Select(h => Loop(h, scale))];
        double exact = Exactness * scale;
        Brep[] bases = Brep.CreatePlanarBreps([outer, .. holes], exact) ?? [];
        if (bases.Length == 1)
        {
            Point3d start = outer.PointAtStart;
            using LineCurve path = new(start, start + direction);
            Brep? solid = bases[0].Faces[0].CreateExtrusion(path, true);
            if (solid is { IsSolid: true, IsValid: true })
            {
                return Outward(solid);
            }
        }
        throw new InvalidOperationException("Rhino could not build a part of this shape.");
    }

    /// <summary>The solids that a shape cuts from its main solid: the openings of a wall.</summary>
    internal static List<Brep> Cutters(JsonElement body, double scale) =>
        [.. body.GetProperty("minus").EnumerateArray().SelectMany(b => Build(b, scale))];

    private static Curve Loop(JsonElement curves, double scale)
    {
        Curve[] pieces = [.. curves.EnumerateArray().Select(c => Nurbs(c, scale))];
        if (pieces.All(c => c.Degree == 1 && c is NurbsCurve { Points.Count: 2 }))
        {
            // Corners in one polyline give one clean face for each side.
            return new PolylineCurve([.. pieces.Select(c => c.PointAtStart), pieces[0].PointAtStart]);
        }
        Curve[] joined = Curve.JoinCurves(pieces, Exactness * scale, true);
        return joined.Length == 1 && joined[0].IsClosed
            ? joined[0]
            : throw new InvalidOperationException("The outline of a part is not closed.");
    }

    private static NurbsCurve Nurbs(JsonElement curve, double scale)
    {
        int degree = curve.GetProperty("degree").GetInt32();
        double[][] points = curve.GetProperty("points").Deserialize<double[][]>()!;
        double[] weights = curve.GetProperty("weights").Deserialize<double[]>()!;
        double[] knots = curve.GetProperty("knots").Deserialize<double[]>()!;
        NurbsCurve made = new(3, weights.Any(w => w != 1), degree + 1, points.Length);
        for (int i = 0; i < points.Length; i++)
        {
            Point3d p = new Point3d(points[i][0], points[i][1], points[i][2]) * scale;
            made.Points.SetPoint(i, p, weights[i]);
        }
        // Rhino leaves out the first and the last knot.
        for (int i = 0; i < made.Knots.Count; i++)
        {
            made.Knots[i] = knots[i + 1];
        }
        return made;
    }

    private static List<Brep> Join(List<Brep> solids, double scale)
    {
        if (solids.Count < 2)
        {
            return solids;
        }
        Brep[]? joined = Brep.CreateBooleanUnion(solids, Exactness * scale);
        foreach (Brep solid in joined ?? [])
        {
            // Parts on top of each other would keep a line where they meet.
            solid.MergeCoplanarFaces(Exactness * scale);
        }
        return Checked(joined) ?? throw new InvalidOperationException("Rhino could not join the parts of this shape.");
    }

    internal static List<Brep> Cut(List<Brep> from, List<Brep> minus, double scale)
    {
        if (from.Count == 0 || minus.Count == 0)
        {
            return from;
        }
        BoundingBox all = from.Aggregate(BoundingBox.Empty, (box, b) => BoundingBox.Union(box, b.GetBoundingBox(true)));
        foreach (Brep cutter in minus)
        {
            PushOut(cutter, all, scale);
        }
        // Rhino gives nothing back for a solid that no opening reaches, such as a layer behind a niche.
        List<Brep> whole = [.. from.Where(s => !minus.Exists(m => Overlap(s, m, scale)))];
        List<Brep> touched = [.. from.Except(whole)];
        return touched.Count == 0 ? whole : [.. whole, .. CutTouched(touched, [.. minus.Where(m => touched.Exists(s => Overlap(s, m, scale)))], scale)];
    }

    /// <summary>Whether the boxes around two solids have more than a face in common.</summary>
    private static bool Overlap(Brep one, Brep other, double scale)
    {
        BoundingBox both = BoundingBox.Intersection(one.GetBoundingBox(true), other.GetBoundingBox(true));
        return both.IsValid && both.Diagonal.MinimumCoordinate > Exactness * scale;
    }

    private static List<Brep> CutTouched(List<Brep> from, List<Brep> minus, double scale)
    {
        Brep[]? cut = Brep.CreateBooleanDifference(from, minus, Exactness * scale);
        if (Checked(cut) is { } solids)
        {
            return solids;
        }
        // Openings that touch each other can fail together and work one by one.
        List<Brep> rest = from;
        foreach (Brep cutter in minus)
        {
            rest = Checked(Brep.CreateBooleanDifference(rest, [cutter], Exactness * scale))
                ?? throw new InvalidOperationException("Rhino could not cut an opening.");
        }
        return rest;
    }

    /// <summary>
    /// An opening starts exactly at the wall's bottom, so the two have faces in one plane, which Rhino's
    /// Boolean does not handle reliably. Where a level face of the opening lies on the top or bottom of the
    /// wall, it is moved past it. There is nothing of the wall out there, so the result is the same solid.
    /// </summary>
    private static void PushOut(Brep cutter, BoundingBox whole, double scale)
    {
        double near = 10 * Exactness * scale;
        BoundingBox box = cutter.GetBoundingBox(true);
        bool below = Math.Abs(box.Min.Z - whole.Min.Z) < near;
        bool above = Math.Abs(box.Max.Z - whole.Max.Z) < near;
        if ((!below && !above) || !IsBox(cutter, box))
        {
            return;
        }
        double past = 0.01 * scale;
        double bottom = box.Min.Z - (below ? past : 0);
        double top = box.Max.Z + (above ? past : 0);
        Transform stretch = Transform.Scale(
            new Plane(box.Min, Vector3d.ZAxis), 1, 1, (top - bottom) / (box.Max.Z - box.Min.Z));
        cutter.Transform(Transform.Translation(0, 0, bottom - box.Min.Z) * stretch);
    }

    /// <summary>Whether a solid is upright with level ends, so that stretching it up or down adds only there.</summary>
    private static bool IsBox(Brep solid, BoundingBox box) =>
        solid.Vertices.Count == 8 && solid.Faces.Count == 6
        && solid.Vertices.All(v => box.GetCorners().Any(c => c.DistanceTo(v.Location) < 1e-6 * box.Diagonal.Length));

    /// <summary>The result of a Boolean when every part is a good solid, or null.</summary>
    private static List<Brep>? Checked(Brep[]? solids)
    {
        if (solids is null || !solids.All(s => s.IsSolid && s.IsValid))
        {
            return null;
        }
        return [.. solids.Select(Outward)];
    }

    private static Brep Outward(Brep solid)
    {
        if (solid.SolidOrientation == BrepSolidOrientation.Inward)
        {
            solid.Flip();
        }
        return solid;
    }
}