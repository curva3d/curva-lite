using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Display;

/// <summary>The faces where a plane cuts an object.</summary>
/// <param name="Outlines">Their edges.</param>
/// <param name="Fills">What is inside.</param>
internal sealed record CutFace(Polyline[] Outlines, Mesh[] Fills)
{
    public static readonly CutFace None = new([], []);

    public IEnumerable<Line> Edges => Outlines.SelectMany(o => o.GetSegments());
}

/// <summary>
/// Where planes cut closed solids. Rhino only fills the cuts of its own clipping plane objects, and a view has none, so
/// the faces are made here to be drawn. It does not matter which way a plane lies.
/// </summary>
internal static class CutFaces
{
    private const int Most = 20_000;

    /// <summary>The faces of each object. Rhino gives an object that changed another serial number.</summary>
    private static readonly Dictionary<(uint, Limit), CutFace> Made = [];

    static CutFaces() => SeenSpace.BlocksChanged += Made.Clear;

    /// <summary>Where a limit cuts these objects, for those that it does.</summary>
    public static (RhinoObject Item, CutFace Face)[] Of(IEnumerable<RhinoObject> items, Limit limit)
    {
        RhinoObject[] cut = [.. items.Where(i => Crosses(i, limit))];
        RhinoObject[] missing = [.. cut.Where(i => !Made.ContainsKey((i.RuntimeSerialNumber, limit)))];
        if (missing.Length > 0)
        {
            if (Made.Count > Most)
            {
                Made.Clear();
                missing = cut;
            }
            // One by one: side by side, Rhino's cutting is many times slower.
            double tolerance = missing[0].Document?.ModelAbsoluteTolerance ?? RhinoMath.DefaultDistanceToleranceMillimeters;
            foreach (RhinoObject item in missing)
            {
                Made[(item.RuntimeSerialNumber, limit)] = Cut([.. Solids(item, Transform.Identity)], limit, tolerance);
            }
        }
        return [.. cut.Select(i => (i, Made[(i.RuntimeSerialNumber, limit)])).Where(f => f.Item2.Outlines.Length > 0)];
    }

    /// <summary>Whether an object is on both sides. One that only touches the plane is not cut.</summary>
    private static bool Crosses(RhinoObject item, Limit limit)
    {
        (double low, double high) = SeenSpace.Reach(item, limit.Keeps);
        return double.IsFinite(low) && low < limit.Place && high > limit.Place
            && !LevelViews.IsSame(limit.Place, low) && !LevelViews.IsSame(limit.Place, high);
    }

    private static IEnumerable<(GeometryBase, Transform)> Solids(RhinoObject item, Transform place) => item switch
    {
        InstanceObject block => block.InstanceDefinition.GetObjects().SelectMany(part => Solids(part, place * block.InstanceXform)),
        _ when item.Geometry is Brep { IsSolid: true } or Extrusion { IsSolid: true } or Mesh { IsClosed: true } or SubD { IsSolid: true }
            => [(item.Geometry, place)],
        _ => [],
    };

    private static CutFace Cut((GeometryBase Solid, Transform Place)[] solids, Limit limit, double tolerance)
    {
        List<Polyline> outlines = [];
        List<Mesh> fills = [];
        foreach ((GeometryBase solid, Transform place) in solids)
        {
            GeometryBase placed = solid;
            if (!place.IsIdentity)
            {
                placed = solid.Duplicate();
                placed.Transform(place);
            }
            Curve[] loops = [.. Outlines(placed, new Plane(limit.Point, limit.Keeps), tolerance).Where(c => c.IsClosed)];
            foreach (Brep face in loops.Length == 0 ? [] : Brep.CreatePlanarBreps(loops, tolerance) ?? [])
            {
                fills.AddRange(Mesh.CreateFromBrep(face, MeshingParameters.FastRenderMesh) ?? []);
            }
            outlines.AddRange(loops.Select(ToPolyline).OfType<Polyline>());
        }
        return fills.Count == 0 ? CutFace.None : new CutFace([.. outlines], [.. fills]);
    }

    /// <summary>
    /// The same for a solid with only flat sides and straight edges. Its mesh is exact and takes half the time to cut.
    /// Nothing when that does not give closed loops.
    /// </summary>
    private static Curve[]? FlatLoops(Brep brep, Plane plane)
    {
        if (!brep.Faces.All(f => f.IsPlanar()) || !brep.Edges.All(e => e.IsLinear()))
        {
            return null;
        }
        using Mesh whole = new();
        whole.Append(Mesh.CreateFromBrep(brep, MeshingParameters.FastRenderMesh) ?? []);
        Polyline[] loops = Intersection.MeshPlane(whole, plane) ?? [];
        return loops.Length > 0 && loops.All(l => l.IsClosed) ? [.. loops.Select(l => new PolylineCurve(l))] : null;
    }

    /// <summary>Whether a solid has a corner in a plane.</summary>
    private static bool HasCorner(GeometryBase solid, Plane plane, double near) => solid switch
    {
        Brep brep => brep.Vertices.Any(v => Math.Abs(plane.DistanceTo(v.Location)) < near),
        Extrusion extrusion => extrusion.ToBrep() is { } made && HasCorner(made, plane, near),
        Mesh mesh => mesh.Vertices.Any(v => Math.Abs(plane.DistanceTo(v)) < near),
        _ => false,
    };

    /// <summary>The curves where a plane cuts a solid, a surface or a mesh. What its normal points to counts.</summary>
    public static Curve[] Outlines(GeometryBase solid, Plane plane, double tolerance)
    {
        // Rhino leaves gaps where a side of a solid lies in the plane, such as the edge of an opening. Then the cut is
        // made just inside what stays visible, and its faces are put back in the plane.
        Vector3d aside = HasCorner(solid, plane, tolerance * 2) ? plane.Normal * tolerance * 3 : Vector3d.Zero;
        Curve[] loops = [.. Loops(solid, new Plane(plane.Origin + aside, plane.Normal), tolerance)];
        foreach (Curve loop in aside.IsZero ? [] : loops)
        {
            loop.Translate(-aside);
        }
        return loops;
    }

    private static IEnumerable<Curve> Loops(GeometryBase solid, Plane plane, double tolerance)
    {
        switch (solid)
        {
            case Mesh mesh:
                return (Intersection.MeshPlane(mesh, plane) ?? []).Select(p => (Curve)new PolylineCurve(p));
            case Extrusion extrusion:
                return extrusion.ToBrep() is { } made ? Loops(made, plane, tolerance) : [];
            case SubD subD:
                return subD.ToBrep() is { } smooth ? Loops(smooth, plane, tolerance) : [];
            case Brep brep when FlatLoops(brep, plane) is { } flat:
                return flat;
            case Brep brep when Intersection.BrepPlane(brep, plane, tolerance, out Curve[] curves, out _) && curves.Length > 0:
                return Curve.JoinCurves(curves, tolerance * 2);
            default:
                return [];
        }
    }

    private static Polyline? ToPolyline(Curve curve)
    {
        if (curve.TryGetPolyline(out Polyline line))
        {
            return line;
        }
        double step = curve.GetBoundingBox(false).Diagonal.Length / 1000;
        return curve.ToPolyline(step, RhinoMath.ToRadians(5), 0, 0)?.ToPolyline();
    }
}
