using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace CurvaLite.Display;

/// <summary>Whether the part of an object that a view shows is in a selection rectangle.</summary>
internal static class VisiblePart
{
    /// <param name="item">An object that the view shows in part.</param>
    /// <param name="pieces">The pieces that show it.</param>
    /// <param name="pick">The rectangle.</param>
    public static bool Touches(RhinoObject item, Piece[] pieces, PickContext pick) =>
        IsIn(pick, Edges(item, pick.View.ActiveViewport, Transform.Identity), pieces) || IsIn(pick, CutEdges(item, pieces, pick.View.ActiveViewport), pieces);

    /// <summary>
    /// Whether the edge of a face where a live section cuts an object is here. Rhino does not know these edges, and a
    /// wall that goes through the whole section has no others there.
    /// </summary>
    public static bool TouchesCut(RhinoObject item, Piece[] pieces, PickContext pick) => IsIn(pick, CutEdges(item, pieces, pick.View.ActiveViewport), pieces);

    private static IEnumerable<Line> CutEdges(RhinoObject item, Piece[] pieces, RhinoViewport view) =>
        pieces.SelectMany(p => p.Limits).Where(l => l.Keeps.Z == 0 && l.IsFacing(view)).Distinct()
            .SelectMany(l => CutFaces.Of([item], l, isPlan: LevelViews.IsPlan(view))).SelectMany(f => f.Face.Edges);

    private static bool IsIn(PickContext pick, IEnumerable<Line> edges, Piece[] pieces) =>
        edges.Any(edge => pieces.Any(piece => Cut(edge, piece) is { } line && IsIn(pick, line)));

    private static bool IsIn(PickContext pick, Line line) => line.Length > 0
        ? pick.PickFrustumTest(line, out _, out _, out _)
        : pick.PickFrustumTest(line.From, out _, out _);

    /// <summary>The part of a line in a piece. What lies on the border counts.</summary>
    private static Line? Cut(Line line, Piece piece) =>
        piece.Along(line, RhinoMath.SqrtEpsilon * (1 + line.From.MaximumCoordinate)) is { } part
            ? new Line(line.PointAt(part.From), line.PointAt(part.To)) : null;

    /// <summary>The lines that Rhino draws for an object, and those of its box for what has none.</summary>
    private static IEnumerable<Line> Edges(RhinoObject item, RhinoViewport view, Transform place)
    {
        if (item is InstanceObject block)
        {
            return PlanOnlyParts.Visible(block, view).SelectMany(part => Edges(part, view, place * block.InstanceXform));
        }
        IEnumerable<Line> lines = item.Geometry switch
        {
            Curve curve => Pieces(curve),
            Brep brep => brep.GetWireframe(item.Attributes.WireDensity).SelectMany(Pieces),
            Extrusion extrusion => extrusion.GetWireframe().SelectMany(Pieces),
            Mesh mesh => Enumerable.Range(0, mesh.TopologyEdges.Count).Select(mesh.TopologyEdges.EdgeLine),
            SubD subD => subD.DuplicateEdgeCurves().SelectMany(Pieces),
            PointCloud cloud => cloud.GetPoints().Select(p => new Line(p, p)),
            { } other => other.GetBoundingBox(true).GetEdges() ?? [],
            null => [],
        };
        return lines.Select(line =>
        {
            line.Transform(place);
            return line;
        });
    }

    private static IEnumerable<Line> Pieces(Curve curve)
    {
        if (curve.IsLinear())
        {
            return [new Line(curve.PointAtStart, curve.PointAtEnd)];
        }
        // As fine as it can be told apart on the screen.
        double step = curve.GetBoundingBox(false).Diagonal.Length / 1000;
        return curve.ToPolyline(step, RhinoMath.ToRadians(5), 0, 0)?.ToPolyline().GetSegments() ?? [];
    }
}
