using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>What moves with guides besides the objects of Curva Lite, which the core moves: plain Rhino objects.</summary>
internal static class GuideMoves
{
    /// <summary>The user text of an object that was let go from its guides, so that it stays when they move.</summary>
    public const string FreeKey = "CurvaLiteFreeOfGuides";

    /// <summary>A mesh with more corners than this is too slow to test, so it never moves with a guide.</summary>
    private const int MostCorners = 20_000;

    public static bool IsFree(RhinoObject item) => item.Attributes.GetUserString(FreeKey) == "yes";

    /// <summary>The objects of Curva Lite that were let go from their guides.</summary>
    public static IEnumerable<Guid> Free(DocumentModel model) =>
        model.Objects.Keys.Where(id => model.Block(id) is { } block && IsFree(block));

    /// <summary>Let objects go from their guides, or let them follow again.</summary>
    public static void SetFree(RhinoDoc doc, IEnumerable<Guid> ids, bool free)
    {
        foreach (RhinoObject item in ids.Select(id => doc.Objects.FindId(id)).OfType<RhinoObject>())
        {
            ObjectAttributes changed = item.Attributes.Duplicate();
            changed.SetUserString(FreeKey, free ? "yes" : null);
            doc.Objects.ModifyAttributes(item, changed, true);
        }
    }

    /// <summary>The plain Rhino objects that could move with a guide: not ours, not moved already, and not locked.</summary>
    public static PlainObject[] Candidates(DocumentModel model, IReadOnlySet<Guid> moved)
    {
        ObjectEnumeratorSettings which = new() { NormalObjects = true, HiddenObjects = true, LockedObjects = false, ReferenceObjects = false };
        return [.. model.Doc.Objects.GetObjectList(which)
            .Where(o => !moved.Contains(o.Id) && model.Get(o.Id) is null && !IsFree(o))
            .Select(o => Of(o, model.Units)).OfType<PlainObject>()];
    }

    /// <summary>The corners of an object, in metres. Blocks, such as drawings and tables, have none here.</summary>
    private static PlainObject? Of(RhinoObject item, Units units)
    {
        Point3d[] corners = item.Geometry switch
        {
            Rhino.Geometry.Point p => [p.Location],
            Curve c when c.TryGetPolyline(out Polyline line) => [.. line],
            Curve c => [c.PointAtStart, c.PointAtEnd],
            Brep b => [.. b.Vertices.Select(v => v.Location)],
            Extrusion e when e.ToBrep() is { } b => [.. b.Vertices.Select(v => v.Location)],
            Mesh m when m.TopologyVertices.Count <= MostCorners => [.. m.TopologyVertices.Select(v => (Point3d)v)],
            _ => [],
        };
        return corners.Length > 0 ? new PlainObject(item.Id, [.. corners.Select(units.Metres)]) : null;
    }

    /// <summary>Move plain objects as their guides moved. Rhino undoes that with the rest of the change.</summary>
    public static void Move(DocumentModel model, IEnumerable<(Guid[] Ids, Transform Move)> moves) => model.Writing(() =>
    {
        foreach ((Guid[] ids, Transform move) in moves)
        {
            foreach (Guid id in ids)
            {
                model.Doc.Objects.Transform(id, move, true);
            }
        }
    });
}
