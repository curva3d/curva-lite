using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Display;

/// <summary>The faces where a plane cuts an object.</summary>
/// <param name="Outlines">Their edges, with the face on the left.</param>
/// <param name="Fills">What is inside.</param>
/// <param name="Layers">The lines between the layers of a wall or a slab that is cut from top to bottom.</param>
internal sealed record CutFace(Polyline[] Outlines, Mesh[] Fills, Line[] Layers)
{
    public static readonly CutFace None = new([], [], []);

    /// <summary>The solids that are cut, each with a look of its own.</summary>
    public CutPart[] Parts { get; init; } = [];

    /// <summary>Where a floor plan shows a hole that the solid does not have there.</summary>
    public Mesh[] Holes { get; init; } = [];

    /// <summary>The edges of those.</summary>
    public Line[] HoleEdges { get; init; } = [];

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
    private static readonly Dictionary<(uint, Limit, string, bool), CutFace> Made = [];

    static CutFaces() => SeenSpace.BlocksChanged += Made.Clear;

    /// <summary>Where a limit cuts these objects, for those that it does.</summary>
    /// <param name="items">The objects.</param>
    /// <param name="limit">The plane.</param>
    /// <param name="holes">The holes that a floor plan shows in walls, although their solids have none there.</param>
    /// <param name="isPlan">Whether it is for a floor plan, which has other parts of some doors and windows.</param>
    public static (RhinoObject Item, CutFace Face)[] Of(
        IEnumerable<RhinoObject> items, Limit limit, IReadOnlyDictionary<Guid, PlanHoles>? holes = null, bool isPlan = false)
    {
        (uint, Limit, string, bool) KeyOf(RhinoObject i) => (i.RuntimeSerialNumber, limit, holes?.GetValueOrDefault(i.Id)?.Key ?? "", isPlan);
        RhinoObject[] cut = [.. items.Where(i => Crosses(i, limit))];
        RhinoObject[] missing = [.. cut.Where(i => !Made.ContainsKey(KeyOf(i)))];
        if (missing.Length > 0)
        {
            if (Made.Count > Most)
            {
                Made.Clear();
                missing = cut;
            }
            // One by one: side by side, Rhino's cutting is many times slower.
            double tolerance = missing[0].Document?.ModelAbsoluteTolerance ?? RhinoMath.DefaultDistanceToleranceMillimeters;
            ObjectLines[]? walls = null;
            foreach (RhinoObject item in missing)
            {
                if (limit.Keeps.Z == 0 && ObjectRecord.Read(item)?.Kind == ObjectKind.Wall)
                {
                    // All walls at once, as each question looks at the whole model.
                    walls ??= WallLayers(item.Document, limit);
                }
                Made[KeyOf(item)] = Cut(
                    item, [.. Solids(item, Transform.Identity, isPlan)], Layers(item, limit, walls ?? []), limit, tolerance, holes?.GetValueOrDefault(item.Id));
            }
        }
        return [.. cut.Select(i => (i, Made[KeyOf(i)])).Where(f => f.Item2.Outlines.Length > 0)];
    }

    /// <summary>Whether an object is on both sides. One that only touches the plane is not cut.</summary>
    private static bool Crosses(RhinoObject item, Limit limit)
    {
        (double low, double high) = SeenSpace.Reach(item, limit.Keeps);
        return double.IsFinite(low) && low < limit.Place && high > limit.Place
            && !LevelViews.IsSame(limit.Place, low) && !LevelViews.IsSame(limit.Place, high);
    }

    private static IEnumerable<(RhinoObject, Transform)> Solids(RhinoObject item, Transform place, bool isPlan) => item switch
    {
        InstanceObject block => PartLooks.Shown(block).Where(p => !PlanOnlyParts.LeftOut(p, isPlan))
            .SelectMany(part => Solids(part, place * block.InstanceXform, isPlan)),
        _ when item.Geometry is Brep { IsSolid: true } or Extrusion { IsSolid: true } or Mesh { IsClosed: true } or SubD { IsSolid: true }
            => [(item, place)],
        _ => [],
    };

    private static ObjectLines[] WallLayers(RhinoDoc doc, Limit limit) => Models.Find(doc) is { } model
        ? model.Core.WallLayers(model.Units.Metres(limit.Point), [limit.Keeps.X, limit.Keeps.Y]) : [];

    /// <summary>
    /// The lines between the layers of an upright cut through a wall or a slab. Those of a slab go around its sides and its
    /// holes. Where a plane crosses them, the plane between the layers runs from one side to the next.
    /// </summary>
    private static Line[] Layers(RhinoObject item, Limit limit, ObjectLines[] walls)
    {
        if (walls.FirstOrDefault(w => w.Id == item.Id) is { } wall)
        {
            return [.. Units.Of(item.Document).Lines(Transform.Identity, wall.Lines).Select(l => new Line(l[0], l[^1]))];
        }
        if (limit.Keeps.Z != 0 || ObjectRecord.Read(item)?.Kind is not (ObjectKind.Slab or ObjectKind.Roof) || item is not InstanceObject block)
        {
            return [];
        }
        double step = 1e-5 * Units.Of(item.Document).Scale;
        List<(string Plane, Point3d At)> sides = [];
        foreach (RhinoObject part in block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == Definitions.LayerName))
        {
            if (part.Geometry is not Curve curve || !curve.TryGetPolyline(out Polyline around))
            {
                continue;
            }
            around.Transform(block.InstanceXform);
            string plane = PlaneKey(around, step);
            foreach (Line side in around.GetSegments())
            {
                (double a, double b) = ((side.From - limit.Point) * limit.Keeps, (side.To - limit.Point) * limit.Keeps);
                if (a < 0 != b < 0)
                {
                    sides.Add((plane, side.PointAt(a / (a - b))));
                }
            }
        }
        Vector3d along = Vector3d.CrossProduct(limit.Keeps, Vector3d.ZAxis);
        return [.. sides.GroupBy(p => p.Plane).SelectMany(layer => layer.Select(p => p.At).OrderBy(p => (p - limit.Point) * along).Chunk(2))
            .Where(ends => ends.Length == 2).Select(ends => new Line(ends[0], ends[1]))];
    }

    /// <summary>
    /// What the planes of one layer have in common: a level slab layer has its height, a sloping roof layer its slope and
    /// its distance. Rings of the same plane, such as a hole in it, belong together.
    /// </summary>
    private static string PlaneKey(Polyline ring, double step)
    {
        Vector3d normal = Vector3d.Zero;
        for (int i = 0; i + 1 < ring.Count; i++)
        {
            (Point3d a, Point3d b) = (ring[i], ring[i + 1]);
            normal += new Vector3d((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
        }
        if (!normal.Unitize() || ring.Count == 0)
        {
            return "none";
        }
        if (normal.Z < 0 || (normal.Z == 0 && normal.X < 0))
        {
            normal.Reverse();
        }
        double distance = normal * new Vector3d(ring[0]);
        // Whole numbers, because a hole runs the other way round and would write its zeros as "-0".
        return $"{(long)Math.Round(normal.X * 1e4)}:{(long)Math.Round(normal.Y * 1e4)}:{(long)Math.Round(normal.Z * 1e4)}:{(long)Math.Round(distance / step)}";
    }

    private static CutFace Cut(RhinoObject item, (RhinoObject Solid, Transform Place)[] solids, Line[] layers, Limit limit, double tolerance, PlanHoles? holes)
    {
        bool isOne = Definitions.IsSplit(item);
        Plane plane = new(limit.Point, limit.Keeps);
        List<Curve[]> cut = [], open = [];
        List<Polyline> outlines = [];
        List<Mesh> fills = [];
        foreach ((RhinoObject solid, Transform place) in solids)
        {
            GeometryBase placed = solid.Geometry;
            if (!place.IsIdentity)
            {
                placed = placed.Duplicate();
                placed.Transform(place);
            }
            Curve[] closed = [.. Outlines(placed, plane, tolerance).Where(c => c.IsClosed)];
            cut.Add(holes?.Outside(closed, plane, tolerance) ?? closed);
            open.Add(holes?.Inside(closed, plane, tolerance) ?? []);
        }
        foreach (Curve[] loops in isOne ? [AsOne(cut, plane, tolerance)] : cut)
        {
            foreach (Brep face in loops.Length == 0 ? [] : Brep.CreatePlanarBreps(loops, tolerance) ?? [])
            {
                fills.AddRange(Mesh.CreateFromBrep(face, MeshingParameters.FastRenderMesh) ?? []);
            }
            outlines.AddRange(Joints.Directed([.. loops.Select(ToPolyline).OfType<Polyline>()], plane));
        }
        Curve[] around = holes is null ? [] : AsOne(open, plane, tolerance);
        return fills.Count == 0 ? CutFace.None
            : new CutFace([.. outlines], [.. fills], [.. layers.SelectMany(l => Inside(l, outlines, Vector3d.CrossProduct(limit.Keeps, Vector3d.ZAxis)))])
            {
                Parts = [.. solids.Zip(cut, (s, loops) => new CutPart(s.Solid, item, loops, limit, tolerance))],
                Holes = around.Length == 0 ? [] : [.. (Brep.CreatePlanarBreps(around, tolerance) ?? []).SelectMany(f => Mesh.CreateFromBrep(f, MeshingParameters.FastRenderMesh) ?? [])],
                HoleEdges = [.. around.Select(ToPolyline).OfType<Polyline>().SelectMany(l => l.GetSegments())],
            };
    }

    /// <summary>The outlines of faces that lie against each other, such as those of the layers of a wall, as those of one face.</summary>
    public static Curve[] AsOne(IEnumerable<Curve[]> faces, Plane plane, double tolerance)
    {
        Brep[] all = [.. faces.Where(f => f.Length > 0).SelectMany(f => Brep.CreatePlanarBreps(f, tolerance) ?? [])];
        Brep[] one = all.Length > 1 && Brep.CreatePlanarUnion(all, plane, tolerance) is { Length: > 0 } joined ? joined : all;
        foreach (Brep face in one)
        {
            face.MergeCoplanarFaces(tolerance);
        }
        return [.. one.SelectMany(b => b.Loops).Select(l => l.To3dCurve())];
    }

    /// <summary>The parts of an upright line that are on a face, so not where an opening is. A level line of a slab is already.</summary>
    /// <param name="line">The line.</param>
    /// <param name="outlines">The edges of the faces.</param>
    /// <param name="along">The level direction in the plane of the cut. An upright edge has none of its own, only a rounding error.</param>
    private static IEnumerable<Line> Inside(Line line, List<Polyline> outlines, Vector3d along)
    {
        // Only a line that stands upright is cut to the face. One that slopes, as in a roof, or lies level is already where it goes.
        double run = Math.Sqrt((line.FromX - line.ToX) * (line.FromX - line.ToX) + (line.FromY - line.ToY) * (line.FromY - line.ToY));
        if (run > 1e-4 * line.Length)
        {
            return [line];
        }
        List<double> crossings = [];
        foreach (Line edge in outlines.SelectMany(o => o.GetSegments()))
        {
            // Both are in the same upright plane, so only how far along it an edge is counts.
            (double a, double b) = ((edge.From - line.From) * along, (edge.To - line.From) * along);
            if (a < 0 != b < 0)
            {
                crossings.Add(edge.PointAt(a / (a - b)).Z);
            }
        }
        crossings.Sort();
        return crossings.Chunk(2).Where(c => c.Length == 2)
            .Select(c => new Line(new Point3d(line.FromX, line.FromY, c[0]), new Point3d(line.FromX, line.FromY, c[1])));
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

    /// <summary>A curve as a line through points, near enough to be drawn.</summary>
    internal static Polyline? ToPolyline(Curve curve)
    {
        if (curve.TryGetPolyline(out Polyline line))
        {
            return line;
        }
        double step = curve.GetBoundingBox(false).Diagonal.Length / 1000;
        return curve.ToPolyline(step, RhinoMath.ToRadians(5), 0, 0)?.ToPolyline();
    }
}
