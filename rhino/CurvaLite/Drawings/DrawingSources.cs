using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>A piece of geometry of an object, and where it is placed in the model.</summary>
internal readonly record struct Leaf(GeometryBase Geometry, Transform Place, RhinoObject Part);

/// <summary>
/// The objects that drawings can show: solids, surfaces, meshes and curves, also in blocks. What is hidden or does not
/// print is left out, and so are drawings, section lines, and openings, which are only a hole.
/// </summary>
internal static class DrawingSources
{
    private const int Most = 100_000;

    /// <summary>The shape of each piece of an object. Rhino gives an object that changed another serial number.</summary>
    private static readonly Dictionary<(uint Item, int Piece, double Unit), string> Shapes = [];

    static DrawingSources() => SeenSpace.BlocksChanged += Shapes.Clear;

    public static DrawingObject[] Of(RhinoDoc doc)
    {
        double unit = Units.Of(doc).Scale;
        List<DrawingObject> found = [];
        foreach (RhinoObject item in doc.Objects.GetObjectList(new ObjectEnumeratorSettings { LockedObjects = true, HiddenObjects = false, ReferenceObjects = true }))
        {
            if (item.Attributes.Space != ActiveSpace.ModelSpace || !IsDrawn(item) || Shape(doc, item, unit) is not { Length: > 0 } shape)
            {
                continue;
            }
            BoundingBox box = item.Geometry.GetBoundingBox(true);
            if (box.IsValid)
            {
                found.Add(new DrawingObject(item.Id, Numbers(box.Min / unit), Numbers(box.Max / unit), shape));
            }
        }
        return [.. found];
    }

    /// <summary>The geometry of an object that is drawn.</summary>
    /// <param name="item">The object.</param>
    /// <param name="isPlan">Whether it is for a plan drawing. Furniture and elements show their block for plans there, and annotations only there.</param>
    public static IEnumerable<Leaf> Leaves(RhinoObject item, bool isPlan = false)
    {
        if (Models.Find(item.Document)?.Get(item.Id) is { Blocks: { } blocks } known)
        {
            if (known.Kind == ObjectKind.Annotation && !isPlan)
            {
                return [];
            }
            if (isPlan && known.Kind != ObjectKind.Annotation && PlanBlock(item, known) is { } plan)
            {
                return plan.Where(p => p.IsDrawn).Select(p => new Leaf(p.Part.Geometry, p.Place, p.Part));
            }
        }
        return Pieces(item, item.Attributes, Transform.Identity).Where(p => p.IsDrawn).Select(p => new Leaf(p.Part.Geometry, p.Place, p.Part));
    }

    /// <summary>The pieces of the block for plans of furniture or an element, or null when it has none in the file.</summary>
    private static IEnumerable<(RhinoObject Part, Transform Place, bool IsDrawn)>? PlanBlock(RhinoObject item, Tracked known)
    {
        if (known.Blocks?.Plan is not { } name || item is not InstanceObject block || item.Document.InstanceDefinitions.Find(name) is not { } definition)
        {
            return null;
        }
        double[] size = known.BlockScale ?? [1, 1, 1];
        Transform place = block.InstanceXform * Transform.Scale(Plane.WorldXY, size[0], size[1], size[2]);
        return [.. definition.GetObjects().SelectMany(p => Pieces(p, item.Attributes, place))];
    }

    private static double[] Numbers(Point3d p) => [p.X, p.Y, p.Z];

    private static bool IsDrawn(RhinoObject item) =>
        DrawingRecord.Read(item) is null && ObjectRecord.Read(item)?.Kind is not (ObjectKind.Section or ObjectKind.Opening or ObjectKind.Guide);

    /// <summary>All geometry of an object, also what is not drawn, so that each piece always has the same number.</summary>
    private static IEnumerable<(RhinoObject Part, Transform Place, bool IsDrawn)> Pieces(
        RhinoObject item, ObjectAttributes parent, Transform place)
    {
        bool isDrawn = Prints(item, parent);
        if (item is InstanceObject block)
        {
            return IsDrawn(item)
                ? block.InstanceDefinition.GetObjects().SelectMany(p => Pieces(p, item.Attributes, place * block.InstanceXform))
                    .Select(p => (p.Part, p.Place, p.IsDrawn && isDrawn))
                : [];
        }
        bool hasLines = item.Geometry is Curve or Brep or Extrusion or Mesh or SubD or Surface;
        return hasLines ? [(item, place, isDrawn)] : [];
    }

    /// <summary>Whether an object is visible, and on a layer that is visible and prints.</summary>
    private static bool Prints(RhinoObject item, ObjectAttributes parent)
    {
        ObjectAttributes own = item.Attributes;
        if (!own.Visible || !item.Document.Layers.FindIndex(own.LayerIndex).Shows(item.Document))
        {
            return false;
        }
        return own.PlotWeightSource switch
        {
            ObjectPlotWeightSource.PlotWeightFromObject => own.PlotWeight >= 0,
            ObjectPlotWeightSource.PlotWeightFromParent when parent.PlotWeightSource == ObjectPlotWeightSource.PlotWeightFromObject =>
                parent.PlotWeight >= 0,
            _ => true,
        };
    }

    private static bool Shows(this Layer layer, RhinoDoc doc)
    {
        if (layer.PlotWeight < 0)
        {
            return false;
        }
        for (Layer? at = layer; at is not null; at = at.ParentLayerId == Guid.Empty ? null : doc.Layers.FindId(at.ParentLayerId))
        {
            if (!at.IsVisible)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// A text for the shape and place of what is drawn of an object. It is in metres and made from points, so it stays the
    /// same when the file is saved, or scaled to another unit.
    /// </summary>
    private static string Shape(RhinoDoc doc, RhinoObject item, double unit)
    {
        if (ObjectRecord.Read(item)?.Kind is ObjectKind.Space or ObjectKind.Tag)
        {
            // The core knows what a space or a tag looks like. Here it only matters whether it is seen.
            return Prints(item, item.Attributes) ? "seen" : "";
        }
        StringBuilder all = new();
        int index = 0;
        foreach ((RhinoObject part, Transform place, bool isDrawn) in Pieces(item, item.Attributes, Transform.Identity))
        {
            (uint, int, double) key = (item.RuntimeSerialNumber, index++, unit);
            if (!isDrawn)
            {
                continue;
            }
            if (!Shapes.TryGetValue(key, out string? shape))
            {
                if (Shapes.Count > Most)
                {
                    Shapes.Clear();
                }
                Shapes[key] = shape = Hash(Points(part.Geometry).Select(p => place * p / unit));
            }
            all.Append(shape);
            if (CutLook.Of(part, item) is { } look)
            {
                // Another hatch makes a drawing out of date. One without any stays as it was.
                all.Append('[').Append(look.Key(doc)).Append(']');
            }
        }
        return all.ToString();
    }

    private static string Hash(IEnumerable<Point3d> points)
    {
        StringBuilder text = new();
        foreach (Point3d p in points)
        {
            text.Append(CultureInfo.InvariantCulture, $"{Round(p.X)},{Round(p.Y)},{Round(p.Z)};");
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())), 0, 8);
    }

    /// <summary>
    /// To a hundredth of a millimetre. The shift keeps sizes such as 1/16 inch away from the place where rounding turns,
    /// so that another unit does not seem to be another shape.
    /// </summary>
    private static long Round(double metres) => (long)Math.Round((metres * 1e5) + 0.1234);

    /// <summary>Enough points to tell another shape: corners, and places on edges and faces.</summary>
    private static IEnumerable<Point3d> Points(GeometryBase geometry) => geometry switch
    {
        Curve curve => Along(curve),
        Mesh mesh => mesh.Vertices.ToPoint3dArray(),
        Extrusion extrusion => extrusion.ToBrep() is { } made ? Points(made) : [],
        SubD subD => subD.ToBrep() is { } smooth ? Points(smooth) : [],
        Brep brep => brep.Edges.SelectMany(Along).Concat(brep.Faces.SelectMany(Across)),
        Surface surface => Across(surface),
        _ => [],
    };

    private static IEnumerable<Point3d> Along(Curve curve)
    {
        int parts = curve.IsLinear() ? 1 : 16;
        Interval domain = curve.Domain;
        return Enumerable.Range(0, parts + 1).Select(i => curve.PointAt(domain.ParameterAt((double)i / parts)));
    }

    private static IEnumerable<Point3d> Across(Surface surface)
    {
        if (surface.IsPlanar())
        {
            return [];
        }
        (Interval u, Interval v) = (surface.Domain(0), surface.Domain(1));
        double[] at = [0.1, 0.3, 0.5, 0.7, 0.9];
        return at.SelectMany(i => at.Select(j => surface.PointAt(u.ParameterAt(i), v.ParameterAt(j))));
    }
}
