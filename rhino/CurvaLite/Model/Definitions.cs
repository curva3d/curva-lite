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

    /// <summary>What is drawn of a space.</summary>
    public DrawnSpace? Space { get; init; }

    /// <summary>What is drawn of a tag.</summary>
    public DrawnTag? Tag { get; init; }

    /// <summary>The labels of a guide.</summary>
    public GuideLabel[] Labels { get; init; } = [];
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

    /// <summary>
    /// How far the hatch, the lines and the letters of a space lie above its floor, in metres. In the floor itself they
    /// would flicker with the top of a slab.
    /// </summary>
    private const double HatchAbove = 0.001, LinesAbove = 0.002, LettersAbove = 0.003;

    /// <summary>The same for a tag, which can lie on a space.</summary>
    private const double TagAbove = 0.004;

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
            // Older definitions have real texts, so letters need another name.
            content.Append("letters").Append(JsonSerializer.Serialize(shape.Texts));
        }
        if (shape.Space is { } space)
        {
            // Without its pattern it looks different.
            content.Append(JsonSerializer.Serialize(space)).Append(SpaceShape.Pattern(doc, space.Hatch) is not null);
        }
        if (shape.Tag is { } tag)
        {
            content.Append(JsonSerializer.Serialize(tag));
        }
        if (shape.Labels.Length > 0)
        {
            content.Append("labels").Append(JsonSerializer.Serialize(shape.Labels));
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
        MeshingParameters meshes = MeshingParameters.DocumentCurrentSetting(doc);
        Parallel.For(0, missing.Length, i => made[i] = Make(missing[i].Shape, meshes));
        Dictionary<string, string> failed = [];
        for (int i = 0; i < missing.Length; i++)
        {
            if (made[i].Error is { } error)
            {
                failed[missing[i].Name] = error;
                continue;
            }
            // Letters need the document, so they are not made side by side.
            foreach (GeometryBase letter in missing[i].Shape.Texts.SelectMany(t => FilledText.Of(doc, Text(t, Scale(missing[i].Shape)))))
            {
                made[i].Solids.Add(letter);
                made[i].Names.Add("Reference");
            }
            ObjectAttributes[] attributes = [.. made[i].Names.Select(n => Attributes(n, missing[i]))];
            if (missing[i].Shape.Space is { } space)
            {
                AddSpace(space, missing[i], made[i].Solids, ref attributes);
            }
            if (missing[i].Shape.Tag is { } tag)
            {
                attributes = AddTag(tag, missing[i], made[i].Solids);
            }
            foreach (GuideLabel label in missing[i].Shape.Labels)
            {
                attributes = [.. attributes, .. AddLabel(label, missing[i], made[i].Solids)];
            }
            Add(doc, missing[i].Name, made[i].Solids, attributes);
        }
        return failed;
    }

    /// <summary>Adds the hatch, the lines and the letters of a space. They need the document, like all letters.</summary>
    private void AddSpace(DrawnSpace space, (string Name, Shape Shape, int Layer) of, List<GeometryBase> parts, ref ObjectAttributes[] attributes)
    {
        double scale = Scale(of.Shape);
        SpaceShape made = SpaceShape.Make(doc, space, scale);
        List<ObjectAttributes> all = [.. attributes];
        void Put(GeometryBase part, string name, double above, System.Drawing.Color? colour = null)
        {
            part.Translate(0, 0, above * scale);
            parts.Add(part);
            ObjectAttributes own = Attributes(name, of);
            if (colour is { } c)
            {
                (own.ColorSource, own.ObjectColor) = (ObjectColorSource.ColorFromObject, c);
                (own.PlotColorSource, own.PlotColor) = (ObjectPlotColorSource.PlotColorFromObject, c);
            }
            all.Add(own);
        }
        if (SpaceShape.Pattern(doc, space.Hatch) is { } pattern)
        {
            foreach (GeometryBase hatch in made.Floor.SelectMany(f => SpaceShape.Fill(f, space.Hatch, pattern, scale, Point3d.Origin)))
            {
                Put(hatch, "Hatch", HatchAbove, SpaceShape.Colour(space.Hatch));
            }
        }
        if (space is { OutlineInPlan: true, OutlineElsewhere: true })
        {
            // One that only some views show is drawn by those.
            Array.ForEach(made.Outline, line => Put(line, "Outline", LinesAbove));
        }
        if (made.Border is { } border)
        {
            Put(border, "Border", LinesAbove);
        }
        Array.ForEach(made.Letters, letter => Put(letter, "Label", LettersAbove));
        if (parts.Count == 0)
        {
            Put(new LineCurve(Point3d.Origin, new Point3d(0.2 * scale, 0, 0)), "Line", 0);
        }
        attributes = [.. all];
    }

    /// <summary>Adds the letters and the frame of a tag.</summary>
    /// <returns>The attributes of these parts.</returns>
    private ObjectAttributes[] AddTag(DrawnTag tag, (string Name, Shape Shape, int Layer) of, List<GeometryBase> parts)
    {
        double scale = Scale(of.Shape);
        TagShape made = TagShape.Make(doc, tag, scale);
        parts.AddRange(made.Letters);
        List<ObjectAttributes> all = [.. made.Letters.Select(_ => Attributes("Text", of))];
        if (made.Border is { } border)
        {
            parts.Add(border);
            all.Add(Attributes("Frame", of));
        }
        if (parts.Count == 0)
        {
            // Something to select, which does not print.
            parts.Add(new Rhino.Geometry.Point(Point3d.Origin));
            ObjectAttributes unseen = Attributes("Place", of);
            (unseen.PlotWeightSource, unseen.PlotWeight) = (ObjectPlotWeightSource.PlotWeightFromObject, -1);
            all.Add(unseen);
        }
        parts.ForEach(p => p.Translate(0, 0, TagAbove * scale));
        return [.. all];
    }

    /// <summary>Adds the letters and the frame of a label of a guide, which lies in a frame of its own.</summary>
    /// <returns>The attributes of these parts.</returns>
    private ObjectAttributes[] AddLabel(GuideLabel label, (string Name, Shape Shape, int Layer) of, List<GeometryBase> parts)
    {
        double scale = Scale(of.Shape);
        TagShape made = TagShape.Make(doc, label.Drawn, scale);
        Transform place = new Units(scale).Place(label.Frame);
        GeometryBase[] all = [.. made.Letters, .. made.Border is { } border ? (GeometryBase[])[border] : []];
        Array.ForEach(all, p => p.Transform(place));
        parts.AddRange(all);
        return [.. made.Letters.Select(_ => Attributes("Text", of)), .. made.Border is null ? [] : (ObjectAttributes[])[Attributes("Frame", of)]];
    }

    /// <summary>Adds a definition, and frees the attributes that were made for its parts.</summary>
    /// <returns>Its index, or -1 when Rhino refused it.</returns>
    public static int Add(RhinoDoc doc, string name, IEnumerable<GeometryBase> parts, ObjectAttributes[] attributes)
    {
        int made = doc.InstanceDefinitions.Add(name, "", Point3d.Origin, parts, attributes);
        // Rhino has its own copies now. Left to .NET, ours are freed on another thread while Rhino works, and with the
        // hundreds of parts of a railing or a curtain wall that crashed Rhino after about ten changes.
        Array.ForEach(attributes, a => a.Dispose());
        return made;
    }

    /// <summary>
    /// Gives a solid the meshes that shaded views draw. Left to Rhino, the next shaded view waits for them, and it makes
    /// them one solid after the other, which takes 100 ms for a railing of 30 m.
    /// </summary>
    private static void AddMeshes(Brep solid, MeshingParameters how)
    {
        Mesh[] faces = Mesh.CreateFromBrep(solid, how) ?? [];
        // With a mesh for each face they are in the order of the faces. Otherwise Rhino still makes its own.
        for (int i = 0; i < faces.Length && faces.Length == solid.Faces.Count; i++)
        {
            solid.Faces[i].SetMesh(MeshType.Render, faces[i]);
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

    private (List<GeometryBase> Solids, List<string> Names, string? Error) Make(Shape shape, MeshingParameters meshes)
    {
        List<GeometryBase> solids = [];
        List<string> names = [];
        double scale = Scale(shape);
        List<Brep> Build(ShapePart part)
        {
            List<Brep> built = SolidBuilder.Build(part.Body, scale);
            built.ForEach(b => AddMeshes(b, meshes));
            return built;
        }
        try
        {
            // Side by side too, as a railing of 30 m has 286 parts.
            foreach ((string name, List<Brep> built) in shape.Parts.AsParallel().AsOrdered().Select(p => (p.Name, Build(p))).ToArray())
            {
                solids.AddRange(built);
                names.AddRange(built.Select(_ => name));
            }
        }
        catch (AggregateException all) when (all.InnerExceptions[0] is InvalidOperationException or JsonException or KeyNotFoundException)
        {
            return ([], [], all.InnerExceptions[0].Message);
        }
        foreach (double[][] line in shape.Lines)
        {
            solids.Add(new PolylineCurve(line.Select(p => new Point3d(p[0], p[1], p[2]) * scale)));
            names.Add(shape.Kind switch { ObjectKind.Wall or ObjectKind.Slab => LayerName, ObjectKind.Section or ObjectKind.Guide => "Line", _ => "Outline" });
        }
        if (solids.Count == 0 && shape is { Space: null, Tag: null })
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
        return LevelText.Make(text.Text, plane, text.Height * scale);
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
        // slab or a beam, like one more step, like a bar on the glass of a window or a curtain wall, or like a thinner baluster.
        WireDensity = of.Shape is { Kind: ObjectKind.Wall, Lines.Length: > 0 } or { Kind: ObjectKind.Slab or ObjectKind.Column or ObjectKind.Beam or ObjectKind.Window or ObjectKind.Stair or ObjectKind.Railing or ObjectKind.CurtainWall }
            ? -1 : 1,
        ColorSource = ObjectColorSource.ColorFromParent,
        MaterialSource = ObjectMaterialSource.MaterialFromParent,
        LinetypeSource = ObjectLinetypeSource.LinetypeFromParent,
        PlotColorSource = ObjectPlotColorSource.PlotColorFromParent,
        PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromParent,
    };
}