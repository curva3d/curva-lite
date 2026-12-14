using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace CurvaLite.Display;

/// <summary>Whether the part of an object that a view shows is in a selection rectangle.</summary>
internal static class VisiblePart
{
    /// <param name="item">An object that the view shows in part.</param>
    /// <param name="parts">The heights where it shows it.</param>
    /// <param name="pick">The rectangle.</param>
    public static bool Touches(RhinoObject item, Band[] parts, PickContext pick) =>
        Edges(item, Transform.Identity).Any(edge => parts.Any(part => Cut(edge, part) is { } line && IsIn(pick, line)));

    private static bool IsIn(PickContext pick, Line line) => line.Length > 0
        ? pick.PickFrustumTest(line, out _, out _, out _)
        : pick.PickFrustumTest(line.From, out _, out _);

    /// <summary>The piece of a line between two heights.</summary>
    private static Line? Cut(Line line, Band band)
    {
        (double from, double rise) = (line.FromZ, line.ToZ - line.FromZ);
        (double low, double high) = (band.Low ?? double.NegativeInfinity, band.High ?? double.PositiveInfinity);
        if (Math.Abs(rise) < RhinoMath.ZeroTolerance)
        {
            return from >= low && from <= high ? line : null;
        }
        (double a, double b) = ((low - from) / rise, (high - from) / rise);
        (double start, double end) = (Math.Max(0, Math.Min(a, b)), Math.Min(1, Math.Max(a, b)));
        return start <= end ? new Line(line.PointAt(start), line.PointAt(end)) : null;
    }

    /// <summary>The lines that Rhino draws for an object, and those of its box for what has none.</summary>
    private static IEnumerable<Line> Edges(RhinoObject item, Transform place)
    {
        if (item is InstanceObject block)
        {
            return block.InstanceDefinition.GetObjects().SelectMany(part => Edges(part, place * block.InstanceXform));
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
