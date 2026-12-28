using System.Text.Json;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Puts the solids that an object carries on the shape that the core describes: what was added is joined, what was subtracted
/// and what cuts from outside is cut away. The order is the one in which they were attached, and the cuts from outside come last.
/// </summary>
internal static class SolidsOnShape
{
    /// <summary>The solids of a wall that took a solid as its whole shape, with its openings cut out.</summary>
    /// <param name="own">The solid it took.</param>
    /// <param name="carried">What the wall carries.</param>
    /// <param name="body">The core's shape of the wall, from which only the openings are used.</param>
    /// <param name="scale">How much larger the document is than the core's metres, for the object: its solids are written in the same unit as its parts.</param>
    public static List<Brep> OwnWall(CarriedSolid own, CarriedSolids carried, JsonElement body, double scale, JsonElement? fallback = null)
    {
        List<Brep> solids = SolidBlob.Decode(own.Solid, new Units(scale));
        if (carried.Stretch is [double along, double up])
        {
            Transform stretch = Transform.Identity;
            (stretch.M00, stretch.M22) = (along, up);
            solids.ForEach(s => s.Transform(stretch));
        }
        List<Brep> openings = body.GetProperty("kind").GetString() == "difference" ? SolidBuilder.Cutters(body, scale) : [];
        try
        {
            return SolidBuilder.Cut(solids, openings, scale);
        }
        // The core's fallback is in its own frame, so it is only the same wall when the shape is not stretched.
        catch (InvalidOperationException) when (fallback is { ValueKind: JsonValueKind.Array } triangles && carried.Stretch is null)
        {
            return SolidBuilder.FromTriangles(triangles, scale);
        }
    }

    /// <summary>The solids of an object after its added, subtracted and cutting solids are on them.</summary>
    /// <exception cref="InvalidOperationException">Rhino could not combine them.</exception>
    public static List<(string Name, Brep Solid)> Apply(
        CarriedSolids carried, List<(string Name, Brep Solid)> parts, double unit, double scale, double tolerance)
    {
        Units units = new(unit), local = new(scale);
        Transform inFrame = FromModel(carried.Frame, units);
        foreach (CarriedSolid item in carried.Items.OrderBy(i => i.Way == CarriedSolids.Interfere))
        {
            if (item.Way == CarriedSolids.Base)
            {
                continue;
            }
            List<Brep> solids = SolidBlob.Decode(item.Solid, item.Way == CarriedSolids.Interfere ? units : local);
            if (item.Way == CarriedSolids.Interfere)
            {
                solids.ForEach(s => s.Transform(inFrame));
            }
            parts = item.Way == CarriedSolids.Add ? Join(parts, solids, tolerance) : Cut(parts, solids, tolerance);
        }
        return parts;
    }

    /// <summary>From the document into the frame of an object, where its parts are made.</summary>
    private static Transform FromModel(Core.Frame frame, Units units)
    {
        Units metres = new(units.Scale);
        return metres.Place(frame).TryGetInverse(out Transform back) ? back : Transform.Identity;
    }

    private static List<(string Name, Brep Solid)> Cut(List<(string Name, Brep Solid)> parts, List<Brep> cutters, double tolerance)
    {
        List<(string Name, Brep Solid)> result = [];
        foreach ((string name, Brep solid) in parts)
        {
            Brep[] reaching = [.. cutters.Where(c => Touches(solid, c, tolerance))];
            if (reaching.Length == 0)
            {
                result.Add((name, solid));
                continue;
            }
            Brep[]? left = Brep.CreateBooleanDifference([solid], reaching, tolerance);
            if (left is null || left.Any(b => !b.IsSolid || !b.IsValid))
            {
                throw new InvalidOperationException("Rhino could not cut a solid from this object.");
            }
            result.AddRange(left.Select(b => (name, Outward(b))));
        }
        return result;
    }

    private static List<(string Name, Brep Solid)> Join(List<(string Name, Brep Solid)> parts, List<Brep> added, double tolerance)
    {
        List<(string Name, Brep Solid)> result = [.. parts];
        foreach (Brep solid in added)
        {
            int touched = result.FindIndex(p => Overlaps(p.Solid, solid, tolerance));
            // Objects of several solids, such as a door, keep what was added as a solid of its own.
            if (touched < 0 || parts.Count > 1)
            {
                result.Add(("Added", solid));
                continue;
            }
            Brep[]? joined = Brep.CreateBooleanUnion([result[touched].Solid, solid], tolerance);
            if (joined is { Length: > 0 } && joined.All(b => b.IsSolid && b.IsValid))
            {
                result.RemoveAt(touched);
                result.AddRange(joined.Select(b => (parts[0].Name, Outward(b))));
            }
            else
            {
                result.Add(("Added", solid));
            }
        }
        return result;
    }

    /// <summary>Whether two solids really share some space, or touch: their boxes can meet while they do not.</summary>
    public static bool Touches(Brep a, Brep b, double tolerance)
    {
        if (!Overlaps(a, b, tolerance))
        {
            return false;
        }
        Rhino.Geometry.Intersect.Intersection.BrepBrep(a, b, tolerance, out Curve[] curves, out Point3d[] points);
        return curves.Length + points.Length > 0
            || b.Vertices.Any(v => a.IsPointInside(v.Location, tolerance, false))
            || a.Vertices.Any(v => b.IsPointInside(v.Location, tolerance, false));
    }

    /// <summary>Whether two solids share some space, or touch.</summary>
    public static bool Overlaps(Brep a, Brep b, double tolerance)
    {
        BoundingBox box = a.GetBoundingBox(true);
        box.Inflate(tolerance);
        return BoundingBox.Intersection(box, b.GetBoundingBox(true)).IsValid;
    }

    private static Brep Outward(Brep solid)
    {
        if (solid.SolidOrientation == BrepSolidOrientation.Inward)
        {
            solid.Flip();
        }
        return solid;
    }

    /// <summary>The volume of solids, in cubic metres.</summary>
    public static double Volume(IEnumerable<Brep> solids, double scale) =>
        solids.Where(s => s.IsSolid).Sum(s => Math.Abs(VolumeMassProperties.Compute(s)?.Volume ?? 0)) / Math.Pow(scale, 3);
}
