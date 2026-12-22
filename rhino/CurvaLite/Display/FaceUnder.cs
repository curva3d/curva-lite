using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Display;

/// <summary>A place where the line behind a pixel goes through a face.</summary>
/// <param name="Item">The object with the face.</param>
/// <param name="At">How far along the line, from 0 to 1.</param>
/// <param name="IsSeen">Whether the view shows the face there.</param>
internal sealed record FaceHit(RhinoObject Item, double At, bool IsSeen);

/// <summary>The faces behind a pixel. In a shaded view that Rhino has drawn, a click on a face selects its object.</summary>
internal static class FaceUnder
{
    /// <summary>The faces on a line, from near to far. Only of objects that can be selected.</summary>
    public static FaceHit[] Along(RhinoDoc doc, RhinoViewport viewport, Piece[] pieces, Line line)
    {
        ObjectEnumeratorSettings shown = new() { HiddenObjects = false, LockedObjects = false, ViewportFilter = viewport };
        return [.. doc.Objects.GetObjectList(shown).Where(o => o.IsSelectable(true, false, false, false))
            .SelectMany(item => Of(item, viewport, pieces, line)).OrderBy(h => h.At)];
    }

    private static FaceHit[] Of(RhinoObject item, RhinoViewport viewport, Piece[] pieces, Line line)
    {
        double[] hits = [.. Hits(item, viewport, line)];
        // Only the pieces that show this object: a hidden one can stand exactly on the border of what can be seen.
        Piece[] parts = hits.Length == 0 ? [] : SeenSpace.Of(item, viewport, pieces);
        return [.. hits.Select(at => new FaceHit(item, at, IsSeen(parts, line.PointAt(at)))), .. parts.SelectMany(p => OnCuts(item, viewport, p, line))];
    }

    /// <summary>Where a line meets the filled faces where a piece cuts an object. A plan shows the cut of a stair as a line.</summary>
    private static IEnumerable<FaceHit> OnCuts(RhinoObject item, RhinoViewport viewport, Piece piece, Line line)
    {
        bool isLine = LevelViews.IsPlan(viewport) && ObjectRecord.Read(item)?.Kind == ObjectKind.Stair;
        return piece.Limits.Where(l => l.IsFacing(viewport) && !(isLine && l.Keeps.Z < 0))
            .SelectMany(l => CutFaces.Of([item], l, isPlan: LevelViews.IsPlan(viewport))).SelectMany(f => f.Face.Fills)
            .SelectMany(m => Intersection.MeshLine(m, line, out _) ?? []).Where(at => IsSeen([piece], at))
            .Select(at => new FaceHit(item, line.ClosestParameter(at), true));
    }

    /// <summary>Whether a line meets a face of an object where the view shows it.</summary>
    public static bool IsSeen(RhinoObject item, RhinoViewport viewport, Piece[] pieces, Line line) => Hits(item, viewport, line).Any(at => IsSeen(pieces, line.PointAt(at)));

    private static bool IsSeen(Piece[] pieces, Point3d place) =>
        pieces.Any(p => p.Along(new Line(place, place), RhinoMath.SqrtEpsilon * (1 + place.MaximumCoordinate)) is not null);

    private static Mesh[] Faces(RhinoObject item)
    {
        if (item.Geometry is Mesh mesh)
        {
            return [mesh];
        }
        Mesh[] made = item.GetMeshes(MeshType.Render) ?? [];
        // Rhino makes them when it draws the object for the first time, and something hidden may not have been drawn yet.
        return made.Length == 0 && item.CreateMeshes(MeshType.Render, item.GetRenderMeshParameters(), false) > 0
            ? item.GetMeshes(MeshType.Render) ?? [] : made;
    }

    private static IEnumerable<double> Hits(RhinoObject item, RhinoViewport viewport, Line line)
    {
        if (!Intersection.LineBox(line, item.Geometry.GetBoundingBox(false), 0, out _))
        {
            return [];
        }
        if (item is InstanceObject block)
        {
            // A part of the length is the same in the block as in the model.
            return block.InstanceXform.TryGetInverse(out Transform back) && line.Transform(back)
                ? PlanOnlyParts.Visible(block, viewport).SelectMany(part => Hits(part, viewport, line)) : [];
        }
        return Faces(item).SelectMany(m => Intersection.MeshLine(m, line, out _) ?? []).Select(line.ClosestParameter);
    }
}
