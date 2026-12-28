using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>Writes what the core says about objects to their blocks, changing only what differs.</summary>
internal sealed class BlockWriter(DocumentModel model)
{
    private sealed record Target(Tracked Tracked, Shape? Shape, InstanceObject? Block, int Layer)
    {
        public Guid Id => Tracked.Record.Id;
    }

    private readonly RhinoDoc doc = model.Doc;
    private readonly Units units = model.Units;
    private readonly Definitions definitions = new(model.Doc);
    private readonly List<Guid> replaced = [];

    /// <summary>The objects whose volume with their solids is not what their record says.</summary>
    public List<(Guid Id, double Volume)> Measured { get; } = [];

    public void Write(Changes changes)
    {
        // An object can be in the changes twice (a stair made and changed in the same step): the later state
        // is the one to write, so its block gets the name of its current shape.
        List<Target> items = [.. ToWrite(changes).GroupBy(i => i.Id).Select(g => g.Last())];
        FindMissingShapes(items);
        items.ForEach(i => definitions.Prepare(i.Shape));
        Dictionary<Target, string> names = items.Where(i => i.Shape is not null)
            .ToDictionary(i => i, i => definitions.Name(i.Shape!, i.Layer));
        Dictionary<string, string> failed = definitions.Add(names.Select(n => (n.Value, n.Key.Shape!, n.Key.Layer)));
        // Each failure names its object, and says that the shape on screen is the old one, so that it is never stale in silence.
        model.Report(names.Where(n => failed.ContainsKey(n.Value))
            .Select(n => new Problem(n.Key.Id, $"Rhino could not make this shape, so the one on screen is the old one: {failed[n.Value]}")));
        foreach (Target item in items.Where(i => i.Shape?.Carried is not null))
        {
            if (names.TryGetValue(item, out string? name) && definitions.Measured.TryGetValue(name, out double volume)
                && Differs(item.Tracked.Record, volume))
            {
                Measured.Add((item.Id, volume));
            }
        }
        foreach (Target item in items)
        {
            Write(item, Definition(item, names.GetValueOrDefault(item), failed));
            model.Track(item.Tracked);
        }
    }

    /// <summary>The shapes of all objects in an answer that have one, with their places, to show them before they are made.</summary>
    public (Guid Id, (GeometryBase Part, ObjectAttributes Look)[] Parts, Transform Place)[] Shown(Changes changes, int most) =>
        [.. ToWrite(changes).Where(i => i.Shape is not null).Take(most).Select(i => (i.Id, definitions.Parts(i.Shape!, i.Layer), units.Place(i.Tracked.Frame)))];

    /// <summary>Put a block back where the core has it, with its record.</summary>
    public void PutBack(Tracked known)
    {
        if (model.Block(known.Record.Id) is { } block)
        {
            Write(new Target(known, null, block, block.Attributes.LayerIndex), block.InstanceDefinition);
            model.Track(known);
        }
    }

    /// <summary>
    /// Objects of a file that was opened whose block shows another shape than the core makes: an older version, or the one
    /// of OPO in it, made it in another way.
    /// </summary>
    public IEnumerable<Guid> FindOutdated(Changes all) =>
        [.. ToWrite(all).Where(i => i.Shape is { } shape && Definitions.IsOurs(i.Block?.InstanceDefinition)
                && i.Block!.InstanceDefinition.Name != definitions.Name(shape, i.Layer))
            .Select(i => i.Id)];

    private static bool Differs(ObjectRecord record, double volume)
    {
        using JsonDocument json = JsonDocument.Parse(record.Text);
        double? known = CarriedSolids.Measured(json.RootElement);
        return known is not { } k || Math.Abs(k - volume) > 1e-9 * Math.Max(1, Math.Abs(volume));
    }

    /// <summary>A definition that may not be needed any more.</summary>
    public void Forget(Guid definition) => replaced.Add(definition);

    public void DeleteUnused() => definitions.DeleteUnused(replaced);

    private IEnumerable<Target> ToWrite(Changes changes) => changes.Walls.Select(ToWrite).Concat(changes.Doors.Select(ToWrite))
        .Concat(changes.Slabs.Select(ToWrite)).Concat(changes.Roofs.Select(ToWrite)).Concat(changes.Members.Select(ToWrite)).Concat(changes.Stairs.Select(ToWrite))
        .Concat(changes.Railings.Select(ToWrite)).Concat(changes.CurtainWalls.Select(ToWrite)).Concat(changes.Spaces.Select(ToWrite))
        .Concat(changes.Tags.Select(ToWrite)).Concat(changes.Sections.Select(ToWrite))
        .Concat(changes.Guides.Select(ToWrite)).Concat(changes.Furniture.Select(ToWrite));

    private Target ToWrite(ChangedWall w)
    {
        bool made = (w.ShapeChanged || CarriedSolids.HasCutters(w.Record)) && w.Solid.ValueKind == JsonValueKind.Object;
        return ToWrite(Tracked.From(w), made ? ShapeOf(w) : null);
    }

    /// <summary>The shape of a wall that could be made.</summary>
    internal static Shape ShapeOf(ChangedWall w) =>
        new(ObjectKind.Wall, w.Parts.Length > 0 ? Parts(w.Parts) : Parts(w), w.Length / w.Scale, w.Scale)
        {
            Lines = w.LayerLines,
            LayerArcs = w.LayerArcs,
            Looks = w.Looks,
            Carried = CarriedSolids.Of(w.Record, w.Frame, w.Stretch),
        };

    private Target ToWrite(ChangedSlab s)
    {
        bool made = (s.ShapeChanged || CarriedSolids.HasCutters(s.Record)) && s.Solid.ValueKind == JsonValueKind.Object;
        return ToWrite(Tracked.From(s), made ? ShapeOf(s) : null);
    }

    /// <summary>The shape of a slab that could be made.</summary>
    internal static Shape ShapeOf(ChangedSlab s)
    {
        // Pieces that touch in one corner cannot be one solid, so each is a part of its own.
        JsonElement[] pieces = s.Solid.GetProperty("kind").GetString() == "union" ? [.. s.Solid.GetProperty("of").EnumerateArray()] : [s.Solid];
        ShapePart[] parts = s.Parts.Length > 0 ? Parts(s.Parts, fallback: s.Fallback) : [.. pieces.Select(p => new ShapePart("Slab", p))];
        return new(ObjectKind.Slab, parts, 0, s.Scale) { Lines = s.LayerLines, Looks = s.Looks, Carried = CarriedSolids.Of(s.Record, s.Frame) };
    }

    private Target ToWrite(ChangedRoof r)
    {
        bool made = (r.ShapeChanged || CarriedSolids.HasCutters(r.Record)) && r.Solid.ValueKind == JsonValueKind.Object;
        return ToWrite(Tracked.From(r), made ? ShapeOf(r) : null);
    }

    /// <summary>The shape of a roof that could be made: one part for each slope, or for each layer of each slope.</summary>
    internal static Shape ShapeOf(ChangedRoof r)
    {
        JsonElement[] slopes = r.Solid.GetProperty("kind").GetString() == "union" ? [.. r.Solid.GetProperty("of").EnumerateArray()] : [r.Solid];
        ShapePart[] parts = r.Parts.Length > 0 ? Parts(r.Parts) : [.. slopes.Select(p => new ShapePart("Roof", p))];
        return new(ObjectKind.Roof, parts, 0, r.Scale) { Lines = r.LayerLines, Looks = r.Looks, Carried = CarriedSolids.Of(r.Record, r.Frame) };
    }

    private Target ToWrite(ChangedMember m)
    {
        bool made = (m.ShapeChanged || CarriedSolids.HasCutters(m.Record)) && m.Solid.ValueKind == JsonValueKind.Object;
        return ToWrite(Tracked.From(m), made ? ShapeOf(m) : null);
    }

    /// <summary>The solid of a column or a beam, and the coating of a column as a part of its own, so that it has its own layer, material and section style.</summary>
    private static ShapePart[] PartsOf(ChangedMember m)
    {
        ShapePart plain = new(ObjectRecord.FromMember(m.Record).Kind.ToString(), m.Solid, Fallback: m.Fallback);
        return m.Coating is { ValueKind: JsonValueKind.Object } coating ? [plain, new ShapePart("Coating", coating)] : [plain];
    }

    private static Shape PlainOf(ChangedMember m) =>
        new(ObjectRecord.FromMember(m.Record).Kind, PartsOf(m), m.Length / m.Scale, m.Scale) { Looks = m.Looks, Carried = CarriedSolids.Of(m.Record, m.Frame) };

    /// <summary>The shape of a column or a beam that could be made.</summary>
    internal static Shape ShapeOf(ChangedMember m)
    {
        ObjectKind kind = ObjectRecord.FromMember(m.Record).Kind;
        if (m.Blocks?.Model is { } block)
        {
            // The height and the profile do not stretch the block: it is drawn as it is, at the point of the column.
            return new(kind, [], m.Length / m.Scale, m.Scale) { Nested = [new NestedBlock(block, [1, 1, 1])], Box = [], Looks = m.Looks, Plain = PlainOf(m) };
        }
        return PlainOf(m);
    }

    private Target ToWrite(ChangedStair s)
    {
        bool made = (s.ShapeChanged || CarriedSolids.HasCutters(s.Record)) && s.Solid.ValueKind == JsonValueKind.Object;
        return ToWrite(Tracked.From(s), made ? ShapeOf(s) : null);
    }

    /// <summary>The solids of a stair. Only a stair whose style gives a part a material is drawn part by part, so that each
    /// part takes its material; any other is one solid, as it was.</summary>
    private static ShapePart[] StairParts(ChangedStair s) =>
        s.Split && s.Parts.Length > 0
            ? [.. s.Parts.Select(p => new ShapePart(p.Name, p.Solid, p.Material))]
            : [new ShapePart("Stair", s.Solid)];

    /// <summary>The shape of a stair that could be made.</summary>
    internal static Shape ShapeOf(ChangedStair s) => new(ObjectKind.Stair, StairParts(s), 0, s.Scale)
    {
        Looks = s.Looks,
        Carried = CarriedSolids.Of(s.Record, s.Frame),
    };

    private Target ToWrite(ChangedRailing r) =>
        ToWrite(Tracked.From(r), (r.ShapeChanged || CarriedSolids.HasCutters(r.Record)) && r.Parts.Length > 0 ? ShapeOf(r) : null);

    /// <summary>The shape of a railing that could be made.</summary>
    internal static Shape ShapeOf(ChangedRailing r) => new(ObjectKind.Railing, Parts(r.Parts), r.Length / r.Scale, r.Scale)
    {
        Looks = r.Looks,
        Carried = CarriedSolids.Of(r.Record, r.Frame),
    };

    private Target ToWrite(ChangedCurtainWall w) =>
        ToWrite(Tracked.From(w), (w.ShapeChanged || CarriedSolids.HasCutters(w.Record)) && w.Parts.Length > 0 ? ShapeOf(w) : null);

    /// <summary>The shape of a curtain wall that could be made.</summary>
    internal static Shape ShapeOf(ChangedCurtainWall w) => new(ObjectKind.CurtainWall, Parts(w.Parts, w.OwnMaterials), w.Length / w.Scale, w.Scale)
    {
        Looks = w.Looks,
        Carried = CarriedSolids.Of(w.Record, w.Frame),
    };

    private Target ToWrite(ChangedSpace s) => ToWrite(Tracked.From(s), s.ShapeChanged ? ShapeOf(s) : null);

    /// <summary>The shape of a space. It is in real metres, so it has no scale of its own.</summary>
    internal static Shape ShapeOf(ChangedSpace s) => new(ObjectKind.Space, [], 0, 1) { Space = s.Drawn, Looks = s.Looks };

    private Target ToWrite(ChangedTag t) => ToWrite(Tracked.From(t), t.ShapeChanged ? ShapeOf(t) : null);

    /// <summary>The shape of a tag. Like that of a space, it is in real metres.</summary>
    internal static Shape ShapeOf(ChangedTag t) => new(ObjectKind.Tag, [], 0, 1) { Tag = t.Drawn, Looks = t.Looks };

    private static ShapePart[] Parts(SolidPart[] parts, int[]? own = null, JsonElement[]? fallback = null) =>
        [.. parts.Select((p, i) => new ShapePart(p.Part, p.Body, own?.Contains(i) == true ? p.Material : null,
            fallback is { } f && i < f.Length ? f[i] : null))];

    private Target ToWrite(ChangedDoor d)
    {
        bool made = (d.ShapeChanged || CarriedSolids.HasCutters(d.Record)) && d.Parts.Length + d.Outline.Length > 0;
        return ToWrite(Tracked.From(d), made ? ShapeOf(d) : null);
    }

    /// <summary>The shape of a door or an opening that could be made.</summary>
    internal static Shape ShapeOf(ChangedDoor d) => d.Blocks?.Model is { } block
        ? new(ObjectRecord.FromDoor(d.Record).Kind, [], 0, d.Scale) { Lines = d.Outline, Nested = [new NestedBlock(block, [1, 1, 1])], Looks = d.Looks, Plain = ShapeOfParts(d) }
        : ShapeOfParts(d);

    private static Shape ShapeOfParts(ChangedDoor d) => new(
        ObjectRecord.FromDoor(d.Record).Kind, [.. d.Parts.Select(p => new ShapePart(p.Part, p.Body))], 0, d.Scale)
    { Lines = d.Outline, Looks = d.Looks, Carried = CarriedSolids.Of(d.Record, d.Frame) };

    private Target ToWrite(ChangedSection s) => ToWrite(Tracked.From(s), s.ShapeChanged
        ? new Shape(ObjectKind.Section, [], s.Handles.Length / s.Scale, s.Scale)
        {
            Lines = s.Lines, Texts = s.Texts, Fills = s.Fills, Blocks = s.Blocks, Looks = SectionLooks.Of(s.Style),
        } : null);

    private Target ToWrite(ChangedFurniture f) =>
        ToWrite(Tracked.From(f), f.ShapeChanged ? ShapeOf(f) : null);

    /// <summary>The shape of furniture, an element or an annotation: the block of the file that it is drawn from, in its place.</summary>
    internal static Shape ShapeOf(ChangedFurniture f)
    {
        ObjectKind kind = Tracked.ObjectRecordKind(f.Record);
        // An annotation is a symbol of plans that shows everywhere; furniture shows its plan block in plans only.
        string? name = kind == ObjectKind.Annotation ? f.Blocks.Plan : f.Blocks.Model;
        NestedBlock[] nested = name is null ? [] : [new NestedBlock(name, f.Scale)];
        return new Shape(kind, [], 0, 1) { Nested = nested, Box = f.Lines, Looks = f.Looks };
    }

    private Target ToWrite(ChangedGuide g) => ToWrite(Tracked.From(g), g.ShapeChanged ? ShapeOf(g) : null);

    /// <summary>The shape of a guide: its line, and its labels, which are in real metres like a tag.</summary>
    internal static Shape ShapeOf(ChangedGuide g) => new(ObjectKind.Guide, [], 0, 1) { Lines = g.Lines, Labels = g.Labels, Looks = g.Looks };

    private Target ToWrite(Tracked tracked, Shape? shape)
    {
        InstanceObject? block = model.Block(tracked.Record.Id);
        return new Target(tracked, shape, block, block?.Attributes.LayerIndex ?? HomeLayers.For(doc, tracked.Kind));
    }

    private static ShapePart[] Parts(ChangedWall w)
    {
        bool isEmpty = w.Solid.GetProperty("kind").GetString() == "union" && w.Solid.GetProperty("of").GetArrayLength() == 0;
        return isEmpty ? [] : [new ShapePart("Wall", w.Solid, Fallback: w.Fallback)];
    }

    /// <summary>
    /// The core leaves out a shape that did not change. It is still needed when the block is new or has
    /// moved to another layer.
    /// </summary>
    private void FindMissingShapes(List<Target> items)
    {
        Guid[] ids = [.. items.Where(i => i.Shape is null && !HasDefinition(i)).Select(i => i.Id)];
        if (ids.Length == 0)
        {
            return;
        }
        Changes full = model.Core.Shapes(ids);
        Dictionary<Guid, Target> found = ToWrite(full).ToDictionary(i => i.Id);
        for (int i = 0; i < items.Count; i++)
        {
            items[i] = found.GetValueOrDefault(items[i].Id, items[i]);
        }
    }

    private bool HasDefinition(Target item) =>
        Definitions.IsOurs(item.Block?.InstanceDefinition) && model.Get(item.Id)?.Layer == item.Layer;

    private InstanceDefinition? Definition(Target item, string? name, Dictionary<string, string> failed)
    {
        if (name is not null && !failed.ContainsKey(name))
        {
            return doc.InstanceDefinitions.Find(name);
        }
        if (item.Block is { } block)
        {
            return block.InstanceDefinition;
        }
        // A new object without a solid still needs something to select.
        double scale = item.Tracked.Record.Scale();
        Shape line = new(item.Tracked.Kind, [], item.Tracked.Length / scale, scale);
        string lineName = definitions.Name(line, item.Layer);
        definitions.Add([(lineName, line, item.Layer)]);
        return doc.InstanceDefinitions.Find(lineName);
    }

    private void Write(Target item, InstanceDefinition? definition)
    {
        if (definition is null)
        {
            throw new CoreException("Rhino could not make a block for an object.");
        }
        Transform place = units.Place(item.Tracked.Frame);
        if (item.Block is not { } block)
        {
            using ObjectAttributes attributes = doc.CreateDefaultAttributes();
            attributes.ObjectId = item.Id;
            attributes.LayerIndex = item.Layer;
            item.Tracked.Record.Write(attributes, units);
            FieldCarry.Write(attributes, item.Tracked.Record, model.Fields);
            if (doc.Objects.AddInstanceObject(definition.Index, place, attributes) != item.Id)
            {
                throw new CoreException("Rhino could not add an object.");
            }
            return;
        }
        if (block.InstanceDefinition.Id != definition.Id || !units.SamePlace(block.InstanceXform, place))
        {
            replaced.Add(block.InstanceDefinition.Id);
            doc.Objects.Replace(item.Id, new InstanceReferenceGeometry(definition.Id, place), true);
        }
        WriteRecord(item.Tracked.Record);
    }

    private void WriteRecord(ObjectRecord record)
    {
        // Replacing made a new Rhino object, so it has to be looked up again.
        if (model.Block(record.Id) is { } block
            && (ObjectRecord.Read(block) != record || ObjectRecord.ReadUnit(block) != units.Scale || FieldCarry.IsStale(block, record, model.Fields)))
        {
            using ObjectAttributes attributes = block.Attributes.Duplicate();
            record.Write(attributes, units);
            FieldCarry.Write(attributes, record, model.Fields);
            doc.Objects.ModifyAttributes(block, attributes, true);
        }
    }
}