using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>Where one solid of an object is cut, such as one layer of a wall.</summary>
/// <param name="part">The solid.</param>
/// <param name="item">The object that it is a part of.</param>
/// <param name="loops">The closed outlines of the cut.</param>
/// <param name="limit">The plane that cuts.</param>
/// <param name="tolerance">How exact the cut is.</param>
internal sealed class CutPart(RhinoObject part, RhinoObject item, Curve[] loops, Limit limit, double tolerance)
{
    private readonly Transform flat = Transform.PlaneToPlane(FrameOf(limit), Plane.WorldXY);
    private (CutLook Look, GeometryBase[] Lines)? hatched;
    private Mesh[]? fills;
    private Line[]? edges;

    /// <summary>The solid.</summary>
    public RhinoObject Part => part;

    /// <summary>How it looks now. The layer of a part can get another section style while the part stays the same.</summary>
    public CutLook? Look => CutLook.Of(part, item);

    /// <summary>What is inside.</summary>
    public Mesh[] Fills => fills ??= [.. Faces(loops).SelectMany(f => Mesh.CreateFromBrep(f, MeshingParameters.FastRenderMesh) ?? [])];

    /// <summary>The edges, flat in the plane as who looks at it sees it.</summary>
    public Line[] Edges => edges ??=
        [.. loops.Select(CutFaces.ToPolyline).OfType<Polyline>().SelectMany(l => l.GetSegments()).Select(l => new Line(flat * l.From, flat * l.To))];

    /// <summary>The hatch of a look in it.</summary>
    public GeometryBase[] Hatch(CutLook look)
    {
        if (hatched is not { } known || known.Look != look)
        {
            GeometryBase[] lines = [.. Faces([.. loops.Select(Flat)]).SelectMany(f => look.Fill(f, Point3d.Origin))];
            flat.TryGetInverse(out Transform back);
            Array.ForEach(lines, l => l.Transform(back));
            hatched = known = (look, lines);
        }
        return known.Lines;
    }

    /// <summary>
    /// The plane of a cut as who looks at it sees it: to the right and up. It starts at the origin of the model, so that hatches
    /// run on from one object to the next, and lie the same in a drawing.
    /// </summary>
    public static Plane FrameOf(Limit limit) => limit.Keeps.Z != 0 ? new Plane(new Point3d(0, 0, limit.Point.Z), Vector3d.ZAxis)
        : new Plane(Point3d.Origin + (limit.Keeps * limit.Place), Vector3d.CrossProduct(limit.Keeps, Vector3d.ZAxis), Vector3d.ZAxis);

    private Curve Flat(Curve curve)
    {
        Curve made = curve.DuplicateCurve();
        made.Transform(flat);
        return made;
    }

    private Brep[] Faces(Curve[] of) => of.Length == 0 ? [] : Brep.CreatePlanarBreps(of, tolerance) ?? [];
}
