using System.Drawing;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Draws many objects of one look in one call. Rhino draws each object that the conduit draws by hand on its own, which
/// costs about 0.1 ms each; a model with hundreds of objects that a hidden level cuts becomes slow that way. Objects of
/// the same colour and material are joined into one mesh and one set of edge lines, which are kept until an object in
/// them changes.
/// </summary>
internal static class CutBatch
{
    /// <summary>Fewer objects of one look than this are drawn one by one, as Rhino does it, to keep their pictures.</summary>
    // Off (huge) since 0.1.2: the joined mesh is shaded and edged differently from Rhino's own drawing. See the picture test.
    internal static int Least = int.MaxValue;

    private const int Most = 64;

    private sealed record Joined(long Signature, Mesh Mesh, Line[] Edges);

    private static readonly Dictionary<string, Joined> Made = [];

    static CutBatch() => SeenSpace.BlocksChanged += Made.Clear;

    /// <summary>Whether the objects can be joined in the mode of this display: only Shaded, where the edges are known (black). The others draw one by one.</summary>
    public static bool IsPossible(DisplayPipeline display) =>
        display.DisplayPipelineAttributes.EnglishName == "Shaded";

    /// <summary>
    /// Draw the groups of at least <see cref="Least"/> objects of one look, and give back all others.
    /// </summary>
    /// <param name="display">The display, with the planes of the piece already set.</param>
    /// <param name="pieceKey">What tells the piece from the others, for the cache.</param>
    /// <param name="items">The objects that the piece shows.</param>
    public static List<RhinoObject> Draw(DisplayPipeline display, string pieceKey, IReadOnlyCollection<RhinoObject> items)
    {
        List<RhinoObject> left = [];
        if (items.Count < Least || !IsPossible(display))
        {
            return [.. items];
        }
        foreach (IGrouping<(int Color, Guid Material), RhinoObject> group in items.GroupBy(i => Look(i, display.Viewport)))
        {
            RhinoObject[] some = [.. group.Where(CanJoin)];
            left.AddRange(group.Where(i => !CanJoin(i)));
            if (some.Length < Least)
            {
                left.AddRange(some);
                continue;
            }
            Joined joined = Find($"{pieceKey}|{group.Key}", some);
            Color color = Color.FromArgb(group.Key.Color);
            Material? material = some[0].GetMaterial(false);
            display.DrawMeshShaded(joined.Mesh, material is null ? new DisplayMaterial(color) : new DisplayMaterial(material));
            if (joined.Edges.Length > 0)
            {
                // Rhino draws the edges of solids black in Shaded, whatever the colour of the object.
                display.DrawLines(joined.Edges, Color.Black, 1);
            }
        }
        return left;
    }

    private static (int, Guid) Look(RhinoObject item, RhinoViewport view) =>
        (item.Attributes.DrawColor(item.Document, view.Id).ToArgb(), item.GetMaterial(false)?.Id ?? Guid.Empty);

    /// <summary>Plain solids and surfaces only: blocks, curves, points and the like keep to Rhino's own drawing.</summary>
    private static bool CanJoin(RhinoObject item) =>
        item.Geometry is Brep or Extrusion && item.GetMeshes(MeshType.Render) is { Length: > 0 };

    private static Joined Find(string key, RhinoObject[] objects)
    {
        long signature = 17;
        foreach (RhinoObject item in objects.OrderBy(o => o.RuntimeSerialNumber))
        {
            signature = unchecked((signature * 31) + item.RuntimeSerialNumber);
        }
        if (Made.TryGetValue(key, out Joined? known) && known.Signature == signature)
        {
            return known;
        }
        if (Made.Count > Most)
        {
            Made.Clear();
        }
        Mesh mesh = new();
        List<Line> edges = [];
        foreach (RhinoObject item in objects)
        {
            foreach (Mesh part in item.GetMeshes(MeshType.Render))
            {
                mesh.Append(part);
            }
            Brep? brep = item.Geometry as Brep ?? (item.Geometry as Extrusion)?.ToBrep();
            foreach (BrepEdge edge in brep?.Edges ?? (IEnumerable<BrepEdge>)[])
            {
                if (edge.ToPolyline(0, 0, 0.1, 0, 0, 0, 0, 0, true) is { } line && line.TryGetPolyline(out Polyline points))
                {
                    edges.AddRange(points.GetSegments());
                }
            }
        }
        Joined joined = new(signature, mesh, [.. edges]);
        Made[key] = joined;
        return joined;
    }
}
