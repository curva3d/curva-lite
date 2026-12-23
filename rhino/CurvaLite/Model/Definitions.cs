using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>A block of the file inside an object, and how much larger than drawn it stands there.</summary>
internal sealed record NestedBlock(string Name, double[] Scale);

/// <summary>One solid of an object, as the core describes it.</summary>
internal sealed record ShapePart(string Name, JsonElement Body, string? Material = null);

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

    /// <summary>Closed outlines that are filled: the arrows of a section line.</summary>
    public double[][][] Fills { get; init; } = [];

    /// <summary>The blocks that stand at the ends of a section line, when its style has block arrows.</summary>
    public SectionBlock[] Blocks { get; init; } = [];

    /// <summary>The reference at the ends of a section line.</summary>
    public SectionText[] Texts { get; init; } = [];

    /// <summary>What is drawn of a space.</summary>
    public DrawnSpace? Space { get; init; }

    /// <summary>What is drawn of a tag.</summary>
    public DrawnTag? Tag { get; init; }

    /// <summary>The solids that the object carries besides its own shape.</summary>
    public CarriedSolids? Carried { get; init; }

    /// <summary>The labels of a guide.</summary>
    public GuideLabel[] Labels { get; init; } = [];

    /// <summary>Blocks of the file that make up an object: furniture, an element or an annotation.</summary>
    public NestedBlock[] Nested { get; init; } = [];

    /// <summary>The box around an object that is drawn from blocks, in metres, for when its block is gone from the file.</summary>
    public double[][][] Box { get; init; } = [];

    /// <summary>What a column or a window is drawn as when its block is gone from the file: its ordinary solids.</summary>
    public Shape? Plain { get; init; }

    /// <summary>Whether it is drawn from blocks of the file.</summary>
    public bool IsFromBlocks => Nested.Length > 0 || Kind is ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation;

    /// <summary>How its parts look, by name, and without a name the rest. Null when all look as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }

    /// <summary>Geometry that Rhino made already, in the document's unit: from a Grasshopper definition, for the block.</summary>
    public IReadOnlyList<(string Name, GeometryBase Geometry)> Ready { get; init; } = [];

    /// <summary>The same for the preview. Without Ready, it is the same geometry.</summary>
    public IReadOnlyList<(string Name, GeometryBase Geometry)> ReadyPreview { get; init; } = [];

    /// <summary>What Ready was made from, so that equal ones share a definition.</summary>
    public string? ReadyKey { get; init; }

    /// <summary>The names of the parts of Ready that show in floor plans only.</summary>
    public IReadOnlyList<string> PlanOnly { get; init; } = [];

    /// <summary>The names of the parts of Ready that no floor plan shows.</summary>
    public IReadOnlyList<string> ModelOnly { get; init; } = [];
}

/// <summary>
/// The block definitions that our objects use. A definition is named after its content and never
/// changes, so a new shape means another definition. The ones that nothing uses any more are deleted.
/// </summary>
internal sealed class Definitions(RhinoDoc doc)
{
    /// <summary>The name of the lines between layers.</summary>
    public const string LayerName = "Layer";

    internal const string Prefix = "Curva Lite ";

    /// <summary>What says in the name of a block that it is ours. What it is comes first, as Rhino's lists show only the start.</summary>
    private const string Mark = " - Curva Lite ";

    /// <summary>
    /// How far the hatch, the lines and the letters of a space lie above its floor, in metres. In the floor itself they
    /// would flicker with the top of a slab.
    /// </summary>
    private const double HatchAbove = 0.001, LinesAbove = 0.002, LettersAbove = 0.003;

    /// <summary>The same for a tag, which can lie on a space.</summary>
    private const double TagAbove = 0.004;

    private readonly double unit = Units.Of(doc).Scale;
    private readonly PartLooks looks = new(doc);

    /// <summary>The volume in cubic metres of what was made with solids attached, by the name of its definition.</summary>
    public Dictionary<string, double> Measured { get; } = [];

    public static bool IsOurs(InstanceDefinition? definition) => definition is { IsDeleted: false } && IsOurName(definition.Name);

    /// <summary>Whether a block name is one that Curva Lite gave: "Wall - Curva Lite HEX", or one that starts with the old prefix.</summary>
    public static bool IsOurName(string? name) =>
        name is not null && (name.Contains(Mark, StringComparison.Ordinal) || name.StartsWith(Prefix, StringComparison.Ordinal));

    /// <summary>Whether each layer of a wall or a slab is a solid of its own, because they look different.</summary>
    public static bool IsSplit(RhinoObject? item) => item is InstanceObject block
        && Array.Exists(block.InstanceDefinition.GetObjects(), p => StyleLooks.IsLayerPart(p.Attributes.Name));

    /// <summary>A new name for a drawing. It stays as it was made, so it is not named after its content.</summary>
    public static string DrawingName() => $"{Prefix}Drawing {Guid.NewGuid().ToString("N")[..16].ToUpperInvariant()}";

    /// <summary>
    /// How much larger a shape is in the document than in its description. When a file gets another unit and
    /// keeps its numbers, the two factors cancel out: rounded, the definition is then the same one.
    /// </summary>
    private double Scale(Shape shape) =>
        double.Parse((unit * shape.Scale).ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>Make what the looks of a shape need and the document does not have. It comes before its name.</summary>
    public void Prepare(Shape? shape)
    {
        if (shape is not null)
        {
            looks.MakeLayers(shape);
        }
    }

    /// <summary>The shape that is really drawn: a column or window whose block is gone is drawn plain, with a message once.</summary>
    private Shape Resolve(Shape shape)
    {
        if (shape.Plain is not { } plain || !shape.Nested.Any(n => doc.InstanceDefinitions.Find(n.Name) is null))
        {
            return shape;
        }
        foreach (NestedBlock gone in shape.Nested.Where(n => doc.InstanceDefinitions.Find(n.Name) is null))
        {
            if (Told.Add((doc.RuntimeSerialNumber, gone.Name)))
            {
                RhinoApp.WriteLine($"Curva Lite: the block '{gone.Name}' is not in this file, so its objects are drawn plain.");
            }
        }
        return plain;
    }

    private static readonly HashSet<(uint, string)> Told = [];

    /// <summary>What a block looks like, so that a changed block gives its arrows another name.</summary>
    private static string Stamp(InstanceDefinition? block)
    {
        if (block is not { IsDeleted: false })
        {
            return "none";
        }
        StringBuilder text = new(block.Id.ToString());
        foreach (RhinoObject part in block.GetObjects())
        {
            BoundingBox box = part.Geometry.GetBoundingBox(true);
            text.Append('|').Append(part.ObjectType).Append(part.Attributes.ObjectColor.ToArgb()).Append(part.Attributes.ColorSource)
                .Append(box.Min.ToString()).Append(box.Max.ToString());
        }
        return text.ToString();
    }

    /// <summary>The name for a shape on a layer in this document's unit.</summary>
    public string Name(Shape shape, int layer)
    {
        shape = Resolve(shape);
        StringBuilder content = new();
        content.Append(Scale(shape).ToString("R", CultureInfo.InvariantCulture)).Append(doc.Layers[layer].Id);
        foreach (ShapePart part in shape.Parts)
        {
            content.Append(part.Name).Append(part.Body.GetRawText()).Append(part.Material);
        }
        if (shape.Lines.Length > 0)
        {
            content.Append(JsonSerializer.Serialize(shape.Lines));
        }
        else if (shape.Parts.Count == 0)
        {
            content.Append(shape.Length.ToString("R", CultureInfo.InvariantCulture));
        }
        foreach (SectionBlock block in shape.Blocks)
        {
            // The block shows when it is in the document, and a triangle when it is not.
            content.Append("block").Append(block.Name).Append(JsonSerializer.Serialize(block.At)).Append(JsonSerializer.Serialize(block.Up))
                .Append(block.Scale).Append(block.Mirrored).Append(Stamp(doc.InstanceDefinitions.Find(block.Name)));
        }
        if (shape.Fills.Length > 0)
        {
            content.Append("fills").Append(JsonSerializer.Serialize(shape.Fills));
        }
        if (shape.Texts.Length > 0)
        {
            // Older definitions have real texts, so letters need another name.
            content.Append("letters").Append(JsonSerializer.Serialize(shape.Texts));
        }
        if (shape.Space is { } space)
        {
            // Without its pattern it looks different.
            content.Append(JsonSerializer.Serialize(space)).Append(SpaceShape.Pattern(doc, space.Hatch.Pattern) is not null);
        }
        if (shape.Tag is { } tag)
        {
            content.Append(JsonSerializer.Serialize(tag));
            if (tag.Block is { } block)
            {
                // The block is the user's, so what it holds is part of what the tag looks like.
                content.Append(TagShape.BlockKey(doc, block));
            }
        }
        if (shape.Carried is { } carried)
        {
            content.Append("carried").Append(carried.Key());
        }
        if (shape.Labels.Length > 0)
        {
            content.Append("labels").Append(JsonSerializer.Serialize(shape.Labels));
        }
        if (shape.ReadyKey is { } ready)
        {
            content.Append("grasshopper").Append(ready);
            content.Append("plan_only").Append(string.Join('\n', shape.PlanOnly));
            content.Append("model_only").Append(string.Join('\n', shape.ModelOnly));
        }
        if (shape.IsFromBlocks)
        {
            // The block itself can change without a new definition, but not whether the file has it.
            content.Append("blocks").Append(JsonSerializer.Serialize(shape.Nested));
            foreach (NestedBlock nested in shape.Nested)
            {
                content.Append(doc.InstanceDefinitions.Find(nested.Name) is not null);
            }
            if (shape.Nested.Any(n => doc.InstanceDefinitions.Find(n.Name) is null))
            {
                content.Append(JsonSerializer.Serialize(shape.Box));
            }
        }
        content.Append(looks.Key(shape, layer));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(content.ToString()));
        return $"{shape.Kind.Words()}{Mark}{Convert.ToHexString(hash, 0, 8)}";
    }

    /// <summary>
    /// Makes the definitions that are missing. Building solids is the slow part and needs no document, so it
    /// is done side by side. Gives back the shapes that Rhino could not build, by name.
    /// </summary>
    public Dictionary<string, string> Add(IEnumerable<(string Name, Shape Shape, int Layer)> wanted)
    {
        var missing = wanted.Select(w => (w.Name, Shape: Resolve(w.Shape), w.Layer)).DistinctBy(w => w.Name).Where(w => doc.InstanceDefinitions.Find(w.Name) is null).ToArray();
        var made = new (List<GeometryBase> Solids, List<string> Names, string? Error, double? Volume)[missing.Length];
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
            ObjectAttributes[] attributes = Finish(missing[i], made[i].Solids, made[i].Names);
            looks.Hide(made[i].Solids, ref attributes, missing[i].Layer);
            if (made[i].Volume is { } volume)
            {
                Measured[missing[i].Name] = volume;
            }
            Add(doc, missing[i].Name, made[i].Solids, attributes);
        }
        return failed;
    }

    /// <summary>The parts of a shape with their looks, without adding them to the document. None when Rhino could not build it.</summary>
    public (GeometryBase Part, ObjectAttributes Look)[] Parts(Shape shape, int layer)
    {
        shape = Resolve(shape);
        (List<GeometryBase> solids, List<string> names, _, _) = Make(shape, MeshingParameters.DocumentCurrentSetting(doc), true);
        ObjectAttributes[] attributes = solids.Count == 0 && shape is { Space: null, Tag: null, IsFromBlocks: false } ? [] : Finish(("", shape, layer), solids, names);
        return [.. solids.Zip(attributes)];
    }

    /// <summary>Adds what needs the document, such as letters, so that it is not made side by side.</summary>
    /// <returns>The attributes of all parts.</returns>
    private ObjectAttributes[] Finish((string Name, Shape Shape, int Layer) of, List<GeometryBase> parts, List<string> names)
    {
        foreach (GeometryBase letter in of.Shape.Texts.SelectMany(t => FilledText.Of(doc, Text(t, Scale(of.Shape)))))
        {
            parts.Add(letter);
            names.Add("Reference");
        }
        ObjectAttributes[] attributes = [.. names.Select(n => Attributes(n, of))];
        if (of.Shape.Space is { } space)
        {
            AddSpace(space, of, parts, ref attributes);
        }
        if (of.Shape.Tag is { } tag)
        {
            attributes = AddTag(tag, of, parts);
        }
        foreach (GuideLabel label in of.Shape.Labels)
        {
            attributes = [.. attributes, .. AddLabel(label, of, parts)];
        }
        if (of.Shape.IsFromBlocks)
        {
            attributes = [.. attributes, .. AddBlocks(of, parts)];
        }
        return attributes;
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
        if (SpaceShape.Pattern(doc, space.Hatch.Pattern) is { } pattern)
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
        foreach (GeometryBase frame in made.Frame)
        {
            parts.Add(frame);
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

    /// <summary>
    /// Adds the blocks of the file that an object is drawn from, as blocks inside its own. When the file lost one, the box around
    /// it stands in its place; an object without any block of the model is a point that does not print, so that it can be selected.
    /// </summary>
    /// <returns>The attributes of these parts.</returns>
    private ObjectAttributes[] AddBlocks((string Name, Shape Shape, int Layer) of, List<GeometryBase> parts)
    {
        List<ObjectAttributes> all = [];
        double scale = Scale(of.Shape);
        foreach (NestedBlock nested in of.Shape.Nested)
        {
            if (doc.InstanceDefinitions.Find(nested.Name) is { } definition)
            {
                Transform size = Transform.Scale(Plane.WorldXY, nested.Scale[0], nested.Scale[1], nested.Scale[2]);
                parts.Add(new InstanceReferenceGeometry(definition.Id, size));
                all.Add(Attributes("Block", of));
                continue;
            }
            foreach (double[][] line in of.Shape.Box)
            {
                parts.Add(new PolylineCurve(line.Select(p => new Point3d(p[0], p[1], p[2]) * scale)));
                all.Add(Attributes("Outline", of));
            }
        }
        if (of.Shape.Nested.Length == 0 && parts.Count == 0)
        {
            parts.Add(new Rhino.Geometry.Point(Point3d.Origin));
            ObjectAttributes unseen = Attributes("Place", of);
            (unseen.PlotWeightSource, unseen.PlotWeight) = (ObjectPlotWeightSource.PlotWeightFromObject, -1);
            all.Add(unseen);
        }
        return [.. all];
    }

    /// <summary>Adds the letters and the frame of a label of a guide, which lies in a frame of its own.</summary>
    /// <returns>The attributes of these parts.</returns>
    private ObjectAttributes[] AddLabel(GuideLabel label, (string Name, Shape Shape, int Layer) of, List<GeometryBase> parts)
    {
        double scale = Scale(of.Shape);
        TagShape made = TagShape.Make(doc, label.Drawn, scale);
        Transform place = new Units(scale).Place(label.Frame);
        GeometryBase[] all = [.. made.Letters, .. made.Frame];
        Array.ForEach(all, p => p.Transform(place));
        parts.AddRange(all);
        return [.. made.Letters.Select(_ => Attributes("Text", of)), .. made.Frame.Select(_ => Attributes("Frame", of))];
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

    /// <summary>Whether two of the solids share a volume, not only a face or an edge.</summary>
    private static bool SolidsOverlap(IEnumerable<Brep> solids, double tolerance)
    {
        Brep[] all = [.. solids];
        for (int i = 0; i < all.Length; i++)
        {
            for (int j = i + 1; j < all.Length; j++)
            {
                BoundingBox both = BoundingBox.Intersection(all[i].GetBoundingBox(true), all[j].GetBoundingBox(true));
                if (!both.IsValid || both.Diagonal.MinimumCoordinate <= tolerance)
                {
                    continue;
                }
                Brep[]? common = Brep.CreateBooleanIntersection([all[i]], [all[j]], tolerance);
                if (common is not null && common.Any(c => c.IsSolid && VolumeMassProperties.Compute(c)?.Volume > tolerance))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private (List<GeometryBase> Solids, List<string> Names, string? Error, double? Volume) Make(Shape shape, MeshingParameters meshes, bool forPreview = false)
    {
        List<GeometryBase> solids = [];
        List<string> names = [];
        double scale = Scale(shape);
        List<Brep> Build(ShapePart part)
        {
            List<Brep> built = shape.Carried?.OwnShape is { } own && part.Name == "Wall"
                ? SolidsOnShape.OwnWall(own, shape.Carried, part.Body, scale)
                : SolidBuilder.Build(part.Body, scale);
            built.ForEach(b => AddMeshes(b, meshes));
            return built;
        }
        try
        {
            // Side by side too, as a railing of 30 m has 286 parts.
            foreach ((string name, List<Brep> built) in shape.Parts.AsParallel().AsOrdered().Select(p => (p.Material is null ? p.Name : p.Name + OwnMaterial + p.Material, Build(p))).ToArray())
            {
                solids.AddRange(built);
                names.AddRange(built.Select(_ => name));
            }
        }
        catch (AggregateException all) when (all.InnerExceptions[0] is InvalidOperationException or JsonException or KeyNotFoundException)
        {
            return ([], [], all.InnerExceptions[0].Message, null);
        }
        double? volume = null;
        if (shape.Carried is { } carried)
        {
            try
            {
                double tolerance = doc.ModelAbsoluteTolerance;
                List<(string Name, Brep Solid)> parts = [.. solids.OfType<Brep>().Zip(names, (s, n) => (n, s))];
                parts = SolidsOnShape.Apply(carried, parts, unit, scale, tolerance);
                parts.ForEach(p => AddMeshes(p.Solid, meshes));
                solids = [.. parts.Select(p => (GeometryBase)p.Solid)];
                names = [.. parts.Select(p => p.Name)];
                volume = SolidsOnShape.Volume(parts.Select(p => p.Solid), unit);
            }
            catch (InvalidOperationException e)
            {
                return ([], [], e.Message, null);
            }
        }
        // Solids that overlap would count their common part twice, so a stair kept as overlapping solids keeps the core's volume.
        if (volume is not null && shape.Kind == ObjectKind.Stair && SolidsOverlap(solids.OfType<Brep>(), doc.ModelAbsoluteTolerance))
        {
            volume = null;
        }
        SectionBlock[] placed = [.. shape.Blocks.Where(b => doc.InstanceDefinitions.Find(b.Name) is { IsDeleted: false })];
        foreach ((string name, GeometryBase geometry) in forPreview && shape.ReadyPreview.Count > 0 ? shape.ReadyPreview : shape.Ready)
        {
            solids.Add(geometry);
            names.Add(name);
        }
        foreach (double[][] line in shape.Lines.Where(l => !placed.Any(b => IsTriangleOf(l, b))))
        {
            solids.Add(new PolylineCurve(line.Select(p => new Point3d(p[0], p[1], p[2]) * scale)));
            names.Add(shape.Kind switch { ObjectKind.Wall or ObjectKind.Slab or ObjectKind.Roof => LayerName, ObjectKind.Section or ObjectKind.Guide => "Line", _ => "Outline" });
        }
        foreach (SectionBlock block in placed)
        {
            solids.Add(new InstanceReferenceGeometry(doc.InstanceDefinitions.Find(block.Name).Id, Placement(block, scale)));
            names.Add("Block");
        }
        foreach (double[][] fill in shape.Fills)
        {
            if (Brep.CreatePlanarBreps(new PolylineCurve(fill.Select(p => new Point3d(p[0], p[1], p[2]) * scale)), 0.0001) is { Length: > 0 } faces)
            {
                solids.Add(faces[0]);
                names.Add("Fill");
            }
        }
        if (solids.Count == 0 && shape is { Space: null, Tag: null, IsFromBlocks: false })
        {
            // A wall inside another has no solid of its own. Its line keeps it visible and selectable.
            Vector3d way = shape.Kind == ObjectKind.Column ? Vector3d.ZAxis : Vector3d.XAxis;
            solids.Add(new LineCurve(Point3d.Origin, Point3d.Origin + (way * Math.Max(shape.Length, 0.01) * scale)));
            names.Add("Line");
        }
        return (solids, names, null, volume);
    }

    /// <summary>Whether a line is the triangle that stands in for a block of this mark.</summary>
    private static bool IsTriangleOf(double[][] line, SectionBlock block) =>
        line.Length == 4 && line[0].SequenceEqual(line[3]) && line.All(p => Math.Abs(p[0] - block.At[0]) <= block.Scale * 0.75 && Math.Abs(p[1] - block.At[1]) <= block.Scale * 0.75);

    /// <summary>Where a block of a section line stands: its base point at the place, its top towards where the line says.</summary>
    private static Transform Placement(SectionBlock block, double scale)
    {
        Vector3d up = new(block.Up[0], block.Up[1], 0);
        Transform turn = Transform.Rotation(Vector3d.YAxis, up.IsTiny() ? Vector3d.YAxis : up, Point3d.Origin);
        Transform mirror = block.Mirrored ? Transform.Mirror(Plane.WorldYZ) : Transform.Identity;
        return Transform.Translation(new Vector3d(block.At[0], block.At[1], block.At[2]) * scale) * turn * mirror * Transform.Scale(Point3d.Origin, block.Scale * scale);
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
    /// Parts look like their block, where its style does not say something else. They are on its layer, because Rhino
    /// hides a part when its layer is off.
    /// </summary>
    /// <summary>Between the name of a part and the material that a cell chose for it.</summary>
    private const char OwnMaterial = '\u001f';

    private ObjectAttributes Attributes(string name, (string Name, Shape Shape, int Layer) of)
    {
        string[] named = name.Split(OwnMaterial);
        ObjectAttributes made = AsBlock(named[0], of);
        looks.Apply(made, of.Shape, of.Layer);
        if (of.Shape.PlanOnly.Contains(named[0]))
        {
            made.SetUserString(Display.PlanOnlyParts.Key, "1");
        }
        if (of.Shape.ModelOnly.Contains(named[0]))
        {
            made.SetUserString(Display.PlanOnlyParts.ModelKey, "1");
        }
        // A material that a cell chose is more particular than what a style says.
        if (named.Length > 1)
        {
            made.MaterialSource = ObjectMaterialSource.MaterialFromObject;
            made.MaterialIndex = PartMaterials.Index(doc, named[1]);
        }
        return made;
    }

    private static ObjectAttributes AsBlock(string name, (string Name, Shape Shape, int Layer) of) => new()
    {
        Name = name,
        LayerIndex = of.Layer,
        // Rhino draws a line through the middle of each face, which would look like one more layer, like a joint in a
        // slab or a beam, like one more step, like a bar on the glass of a window or a curtain wall, or like a thinner baluster.
        WireDensity = of.Shape is { Kind: ObjectKind.Wall, Lines.Length: > 0 } or { Kind: ObjectKind.Slab or ObjectKind.Roof or ObjectKind.Column or ObjectKind.Beam or ObjectKind.Window or ObjectKind.Stair or ObjectKind.Railing or ObjectKind.CurtainWall }
            ? -1 : 1,
        ColorSource = ObjectColorSource.ColorFromParent,
        MaterialSource = ObjectMaterialSource.MaterialFromParent,
        LinetypeSource = ObjectLinetypeSource.LinetypeFromParent,
        PlotColorSource = ObjectPlotColorSource.PlotColorFromParent,
        PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromParent,
    };
}