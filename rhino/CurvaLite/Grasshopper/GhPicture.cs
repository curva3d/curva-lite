using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rhino.Geometry;

namespace CurvaLite.Gh;

/// <summary>The edges of what a definition made, as lines for the picture of the wizard.</summary>
internal static class GhPicture
{
    private const int Most = 3000;

    /// <summary>
    /// Run the definition with the values of a style and give the lines of what its preview pieces show; without lines, why.
    /// </summary>
    public static (Line[] Lines, bool IsDetail)[] Of(GhStyle style, out string problem)
    {
        problem = "";
        try
        {
            Dictionary<string, JsonNode> values = style.Inputs.ToDictionary(i => i.Name, i => i.Editable == "definition" ? i.Default : i.OfStyle);
            string key = Convert.ToHexString(SHA1.HashData(style.Bytes())) + JsonSerializer.Serialize(values) + style.InsertPoint;
            if (!GhTrust.Allowed(style))
            {
                throw new GhException("This definition has not been allowed to run.");
            }
            return Lines(Sample(key, style, values), style.Parts.Where(p => p.Preview).Select(p => p.Name));
        }
        catch (GhException e)
        {
            problem = e.Message;
        }
        catch (Exception e) when (e is IOException or FileNotFoundException or InvalidOperationException or FormatException)
        {
            problem = $"Grasshopper could not run the definition: {e.Message}";
        }
        return [];
    }

    /// <summary>
    /// Run for a picture. A style along a path gets a straight one of 3 m and a height of 1 m, in the unit of the active document.
    /// </summary>
    public static GhResult Sample(string key, GhStyle style, Dictionary<string, JsonNode> values)
    {
        if (style.Path is not { } path)
        {
            return GhRunner.Run(key, style, values);
        }
        if (style.Height is { } height)
        {
            values[height] = JsonValue.Create(1.0)!;
        }
        if (style.Thickness is { } thickness)
        {
            values[thickness] = JsonValue.Create(0.3)!;
        }
        string[] lengths = [.. new[] { style.Height, style.Thickness }.OfType<string>()];
        GhRun run = new(key, values) { Curves = new() { [path] = [[0, 0, 0], [3, 0, 0]] }, Lengths = lengths };
        double scale = Rhino.RhinoDoc.ActiveDoc is { } doc ? Units.Of(doc).Scale : 1;
        (Dictionary<string, JsonNode> scaled, Dictionary<string, Point3d[]> curves) = run.In(scale);
        return GhRunner.Run($"{key} sample {path} {string.Join(' ', lengths)}", style, scaled, curves, scale);
    }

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
