using Rhino.Geometry;

namespace CurvaLite.Gh;

/// <summary>The edges of what a definition made, as lines for the picture of the wizard.</summary>
internal static class GhPicture
{
    private const int Most = 3000;

    public static (Line[] Lines, bool IsDetail)[] Lines(GhResult result, IEnumerable<string> pieces)
    {
        List<Line> lines = [];
        foreach (GeometryBase geometry in result.Pieces.Where(p => pieces.Contains(p.Key)).SelectMany(p => p.Value))
        {
            switch (geometry)
            {
                case Brep brep:
                    foreach (BrepEdge edge in brep.Edges)
                    {
                        lines.AddRange(Segments(edge.EdgeCurve));
                    }
                    break;
                case Mesh mesh:
                    for (int i = 0; i < mesh.TopologyEdges.Count && lines.Count < Most; i++)
                    {
                        lines.Add(mesh.TopologyEdges.EdgeLine(i));
                    }
                    break;
                case Curve curve:
                    lines.AddRange(Segments(curve));
                    break;
            }
        }
        return [([.. lines.Take(Most)], false)];
    }

    private static IEnumerable<Line> Segments(Curve? curve)
    {
        if (curve is null)
        {
            yield break;
        }
        Point3d[] points = [.. Enumerable.Range(0, 13).Select(i => curve.PointAtNormalizedLength(i / 12.0))];
        for (int i = 0; i + 1 < points.Length; i++)
        {
            yield return new Line(points[i], points[i + 1]);
        }
    }
}
