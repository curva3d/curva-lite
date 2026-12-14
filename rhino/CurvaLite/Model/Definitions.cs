using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>One solid of an object, as the core describes it.</summary>
internal sealed record ShapePart(string Name, JsonElement Body);

/// <summary>The shape of an object. Objects with the same shape on the same layer share one block definition.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Parts">Its solids.</param>
/// <param name="Length">The length of the line of a wall or a beam, or the height of a column.</param>
/// <param name="Scale">How many times larger it is than its parts and length say.</param>
internal sealed record Shape(ObjectKind Kind, IReadOnlyList<ShapePart> Parts, double Length, double Scale)
{
    /// <summary>
    /// Lines through these points: the edges of an opening, which has no solids, or the lines between the layers of
    /// a wall or slab. They are ordinary curves, so they also show where Curva Lite is not installed.
    /// </summary>
    public double[][][] Lines { get; init; } = [];

    /// <summary>The reference at the ends of a section line.</summary>
    public SectionText[] Texts { get; init; } = [];
}

/// <summary>
/// The block definitions that our objects use. A definition is named after its content and never
/// changes, so a new shape means another definition. The ones that nothing uses any more are deleted.
/// </summary>
internal sealed class Definitions(RhinoDoc doc)
{
    /// <summary>The name of the lines between layers.</summary>
    public const string LayerName = "Layer";

    private const string Prefix = "Curva Lite ";

    private readonly double unit = Units.Of(doc).Scale;

    public static bool IsOurs(InstanceDefinition? definition) =>
        definition is { IsDeleted: false } && definition.Name.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>A new name for a drawing. It stays as it was made, so it is not named after its content.</summary>
    public static string DrawingName() => $"{Prefix}Drawing {Guid.NewGuid().ToString("N")[..16].ToUpperInvariant()}";

    /// <summary>
    /// How much larger a shape is in the document than in its description. When a file gets another unit and
    /// keeps its numbers, the two factors cancel out: rounded, the definition is then the same one.
    /// </summary>
    private double Scale(Shape shape) =>
        double.Parse((unit * shape.Scale).ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>The name for a shape on a layer in this document's unit.</summary>
    public string Name(Shape shape, int layer)
    {
        StringBuilder content = new();
        content.Append(Scale(shape).ToString("R", CultureInfo.InvariantCulture)).Append(doc.Layers[layer].Id);
        foreach (ShapePart part in shape.Parts)
        {
            content.Append(part.Name).Append(part.Body.GetRawText());
        }
        if (shape.Lines.Length > 0)
        {
            content.Append(JsonSerializer.Serialize(shape.Lines));
        }
        else if (shape.Parts.Count == 0)
        {
            content.Append(shape.Length.ToString("R", CultureInfo.InvariantCulture));
        }
        if (shape.Texts.Length > 0)
        {
            content.Append(JsonSerializer.Serialize(shape.Texts));
        }
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(content.ToString()));
        return $"{Prefix}{shape.Kind} {Convert.ToHexString(hash, 0, 8)}";
    }

    /// <summary>
    /// Makes the definitions that are missing. Building solids is the slow part and needs no document, so it
    /// is done side by side. Gives back the shapes that Rhino could not build, by name.
    /// </summary>
    public Dictionary<string, string> Add(IEnumerable<(string Name, Shape Shape, int Layer)> wanted)
    {
        var missing = wanted.DistinctBy(w => w.Name).Where(w => doc.InstanceDefinitions.Find(w.Name) is null).ToArray();
        var made = new (List<GeometryBase> Solids, List<string> Names, string? Error)[missing.Length];
        Parallel.For(0, missing.Length, i => made[i] = Make(missing[i].Shape));
        Dictionary<string, string> failed = [];
        for (int i = 0; i < missing.Length; i++)
        {
            if (made[i].Error is { } error)
            {
                failed[missing[i].Name] = error;
                continue;
            }
            IEnumerable<ObjectAttributes> attributes = made[i].Names.Select(n => Attributes(n, missing[i]));
            int index = doc.InstanceDefinitions.Add(missing[i].Name, "", Point3d.Origin, made[i].Solids, attributes);
            if (index >= 0)
            {
                Mesh(doc.InstanceDefinitions[index]);
            }
        }
        return failed;
    }

    /// <summary>
    /// Makes the meshes that shaded views draw. That takes a millisecond or two here. Left to Rhino, the next
    /// shaded view waits about 50 ms for them.
    /// </summary>
    private static void Mesh(InstanceDefinition definition)
    {
        foreach (RhinoObject part in definition.GetObjects())
        {
            part.CreateMeshes(MeshType.Render, part.GetRenderMeshParameters(), false);
        }
    }

    /// <summary>Deletes those of these definitions that nothing uses any more.</summary>
    public void DeleteUnused(IEnumerable<Guid> candidates)
    {
        foreach (Guid id in candidates.Distinct())
        {
            InstanceDefinition? definition = doc.InstanceDefinitions.Find(id, true);
            if (IsOurs(definition) && !definition!.InUse(1) && !definition.InUse(2))
            {
                doc.InstanceDefinitions.Delete(definition.Index, true, true);
            }
        }
    }

    private (List<GeometryBase> Solids, List<string> Names, string? Error) Make(Shape shape)
    {
        List<GeometryBase> solids = [];
        List<string> names = [];
        double scale = Scale(shape);
        try
        {
            foreach (ShapePart part in shape.Parts)
            {
                foreach (Brep solid in SolidBuilder.Build(part.Body, scale))
                {
                    solids.Add(solid);
                    names.Add(part.Name);
                }
            }
        }
        catch (Exception e) when (e is InvalidOperationException or JsonException or KeyNotFoundException)
        {
            return ([], [], e.Message);
        }
        foreach (double[][] line in shape.Lines)
        {
            solids.Add(new PolylineCurve(line.Select(p => new Point3d(p[0], p[1], p[2]) * scale)));
            names.Add(shape.Kind switch { ObjectKind.Wall or ObjectKind.Slab => LayerName, ObjectKind.Section => "Line", _ => "Outline" });
        }
        foreach (SectionText text in shape.Texts)
        {
            solids.Add(Text(text, scale));
            names.Add("Reference");
        }
        if (solids.Count == 0)
        {
            // A wall inside another has no solid of its own. Its line keeps it visible and selectable.
            Vector3d way = shape.Kind == ObjectKind.Column ? Vector3d.ZAxis : Vector3d.XAxis;
            solids.Add(new LineCurve(Point3d.Origin, Point3d.Origin + (way * Math.Max(shape.Length, 0.01) * scale)));
            names.Add("Line");
        }
        return (solids, names, null);
    }

    private static TextEntity Text(SectionText text, double scale)
    {
        Plane plane = new(new Point3d(text.At[0], text.At[1], text.At[2]) * scale, Vector3d.ZAxis);
        if (text.Turned)
        {
            plane.Rotate(Math.PI, Vector3d.ZAxis);
        }
        return new TextEntity
        {
            Plane = plane,
            PlainText = text.Text,
            Font = new Rhino.DocObjects.Font("Arial"),
            Justification = TextJustification.MiddleCenter,
            TextHeight = text.Height * scale,
            // A template can enlarge all texts. This one belongs with its arrows.
            DimensionScale = 1,
        };
    }

    /// <summary>
    /// Parts look like their block. They are on its layer, because Rhino hides a block when the layer of its
    /// parts is off.
    /// </summary>
    private static ObjectAttributes Attributes(string name, (string Name, Shape Shape, int Layer) of) => new()
    {
        Name = name,
        LayerIndex = of.Layer,
        // Rhino draws a line through the middle of each face, which would look like one more layer, like a joint in a
        // slab or a beam, or like a bar on the glass of a window.
        WireDensity = of.Shape is { Kind: ObjectKind.Wall, Lines.Length: > 0 } or { Kind: ObjectKind.Slab or ObjectKind.Column or ObjectKind.Beam or ObjectKind.Window }
            ? -1 : 1,
        ColorSource = ObjectColorSource.ColorFromParent,
        MaterialSource = ObjectMaterialSource.MaterialFromParent,
        LinetypeSource = ObjectLinetypeSource.LinetypeFromParent,
        PlotColorSource = ObjectPlotColorSource.PlotColorFromParent,
        PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromParent,
    };
}