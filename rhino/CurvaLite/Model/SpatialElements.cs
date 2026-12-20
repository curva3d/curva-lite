using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite;

/// <summary>
/// The objects in the model that were set to close off rooms, besides walls, curtain walls and columns. It is a text of the
/// object, so undo, copying and saving keep it. The core only gets their outline in plan.
/// </summary>
internal static class SpatialElements
{
    private const string Key = "CurvaLiteSpatialElement";

    /// <summary>How near the straight pieces of an outline are to what is curved, in metres.</summary>
    private const double Near = 0.002;

    private static readonly Dictionary<uint, RoomBarrier[]> Documents = [];

    /// <summary>The outlines of each object. Rhino gives an object that changed another serial number.</summary>
    private static readonly Dictionary<(uint Item, double Unit), RoomBarrier[]> Outlines = [];

    static SpatialElements()
    {
        RhinoDoc.AddRhinoObject += (_, _) => Documents.Clear();
        RhinoDoc.UndeleteRhinoObject += (_, _) => Documents.Clear();
        RhinoDoc.DeleteRhinoObject += (_, _) => Documents.Clear();
        RhinoDoc.ReplaceRhinoObject += (_, _) => Documents.Clear();
        RhinoDoc.ModifyObjectAttributes += (_, _) => Documents.Clear();
        RhinoDoc.CloseDocument += (_, _) => Forget();
        RhinoDoc.UnitsChangedWithScaling += (_, _) => Documents.Clear();
        SeenSpace.BlocksChanged += Forget;
    }

    /// <summary>How many outlines are kept, for tests.</summary>
    internal static int Kept => Outlines.Count;

    private static void Forget()
    {
        Documents.Clear();
        Outlines.Clear();
    }

    /// <summary>What the core has to be told about the surroundings of a room in this document.</summary>
    public static Surroundings Around(RhinoDoc doc)
    {
        if (!Documents.TryGetValue(doc.RuntimeSerialNumber, out RoomBarrier[]? barriers))
        {
            barriers = [.. doc.Objects.GetObjectList(new ObjectEnumeratorSettings { HiddenObjects = true, LockedObjects = true, ReferenceObjects = true })
                .Where(Is).SelectMany(o => Of(o, Units.Of(doc).Scale))];
            Documents[doc.RuntimeSerialNumber] = barriers;
        }
        return new Surroundings(LevelStore.Find(doc)?.List, barriers);
    }

    /// <summary>Whether an object was set to close off rooms.</summary>
    public static bool Is(RhinoObject item) => item.Attributes.GetUserString(Key) is not null;

    /// <summary>Let an object close off rooms, or no longer.</summary>
    public static void Set(RhinoObject item, bool isSet)
    {
        using ObjectAttributes attributes = item.Attributes.Duplicate();
        if (isSet)
        {
            attributes.SetUserString(Key, "1");
        }
        else
        {
            attributes.DeleteUserString(Key);
        }
        item.Document.Objects.ModifyAttributes(item, attributes, true);
    }

    /// <summary>The outlines of an object in plan, one for each of its parts.</summary>
    internal static RoomBarrier[] Of(RhinoObject item, double unit)
    {
        (uint, double) key = (item.RuntimeSerialNumber, unit);
        if (!Outlines.TryGetValue(key, out RoomBarrier[]? found))
        {
            Outlines[key] = found = [.. Pieces(item, Transform.Identity).Select(p => Of(p.Geometry, p.Place, unit)).OfType<RoomBarrier>()];
        }
        return found;
    }

    /// <summary>A curve as points with straight lines between them.</summary>
    public static Point3d[] Points(Curve curve, double unit)
    {
        if (!curve.TryGetPolyline(out Polyline line))
        {
            line = curve.ToPolyline(Near / 2 * unit, RhinoMath.ToRadians(5), 0, 0)?.ToPolyline() ?? [];
        }
        return [.. line];
    }

    private static IEnumerable<(GeometryBase Geometry, Transform Place)> Pieces(RhinoObject item, Transform place) => item is InstanceObject block
        ? block.InstanceDefinition.GetObjects().SelectMany(p => Pieces(p, place * block.InstanceXform))
        : [(item.Geometry, place)];

    private static RoomBarrier? Of(GeometryBase geometry, Transform place, double unit)
    {
        using GeometryBase copy = geometry.Duplicate();
        if (!copy.Transform(place))
        {
            return null;
        }
        (Polyline[] lines, bool isSolid) = copy is Curve curve ? ([[.. Points(curve, unit)]], false) : Mesh(copy, unit) is { } mesh ? Cut(mesh, unit) : ([], false);
        BoundingBox box = copy.GetBoundingBox(true);
        double[][][] flat = [.. lines.Where(l => l.Count > 1).Select(l => l.Select(p => new[] { p.X / unit, p.Y / unit }).ToArray())];
        if (!box.IsValid || flat.Length == 0)
        {
            return null;
        }
        return new RoomBarrier(box.Min.Z / unit, box.Max.Z / unit, isSolid ? flat : [], isSolid ? [] : flat);
    }

    /// <summary>
    /// What is solid is seen from above, so that a door in it does not break it. A surface has no thickness, so it is cut
    /// halfway up.
    /// </summary>
    private static (Polyline[] Lines, bool IsSolid) Cut(Mesh mesh, double unit)
    {
        BoundingBox box = mesh.GetBoundingBox(true);
        if (mesh.IsClosed || box.Max.Z - box.Min.Z < Near * unit)
        {
            Polyline[] outlines = mesh.GetOutlines(Plane.WorldXY) ?? [];
            // A closed line of the core ends where it starts by itself.
            return ([.. outlines.Select(o => mesh.IsClosed && o.IsClosed ? new Polyline(o.Take(o.Count - 1)) : o)], mesh.IsClosed);
        }
        return (Intersection.MeshPlane(mesh, new Plane(box.Center, Vector3d.ZAxis)) ?? [], false);
    }

    private static Mesh? Mesh(GeometryBase geometry, double unit)
    {
        if (geometry is Mesh own)
        {
            return own;
        }
        using MeshingParameters how = new() { SimplePlanes = true, JaggedSeams = false, Tolerance = Near * unit, RefineGrid = true };
        Mesh[]? parts = Brep.TryConvertBrep(geometry) is { } brep ? Rhino.Geometry.Mesh.CreateFromBrep(brep, how) : null;
        if (parts is not { Length: > 0 })
        {
            return null;
        }
        Mesh all = new();
        all.Append(parts);
        all.Vertices.CombineIdentical(true, true);
        return all;
    }
}
