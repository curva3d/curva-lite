using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The edits of the core's interface. Distances are in metres.</summary>
internal static class Edits
{
    public static JsonObject AddWall(Guid id, double[] start, double[] end, JsonObject settings) =>
        Make("add_wall", id, ("start", Flat(start)), ("end", Flat(end)), ("settings", settings.DeepClone()));

    /// <summary>Place a door or an opening, in a wall that is seen or in none.</summary>
    public static JsonObject AddDoor(
        ObjectKind kind, Guid id, double[] at, double[]? direction, double[]? opensTowards, JsonObject settings, SeenWalls? seen = null)
    {
        JsonObject edit = Make("add_door", id, ("kind", kind == ObjectKind.Opening ? "opening" : "door"), ("at", Numbers(at)),
            ("settings", settings.DeepClone()), Heights(seen), Hidden(seen));
        if (direction is not null)
        {
            edit["direction"] = Flat(direction);
        }
        if (opensTowards is not null)
        {
            edit["opens_towards"] = Flat(opensTowards);
        }
        return edit;
    }

    public static JsonObject Change(ObjectKind kind, IEnumerable<Guid> ids, string setting, JsonNode? value) => new()
    {
        ["do"] = kind switch
        {
            ObjectKind.Wall => "change_walls",
            ObjectKind.Slab => "change_slabs",
            ObjectKind.Section => "change_sections",
            _ => "change_doors",
        },
        ["ids"] = Ids(ids),
        ["settings"] = new JsonObject { [setting] = value?.DeepClone() },
    };

    public static JsonObject MoveWallEnd(Guid id, string end, double[] to) =>
        Make("move_wall_end", id, ("end", end), ("to", Flat(to)));

    public static JsonObject StretchWall(Guid id, string end, double[] to) =>
        Make("stretch_wall", id, ("end", end), ("to", Flat(to)));

    public static JsonObject MoveWallTop(Guid id, double z) => Make("move_wall_top", id, ("z", z));

    public static JsonObject MoveWallBottom(Guid id, double z) => Make("move_wall_bottom", id, ("z", z));

    public static JsonObject MoveDoor(Guid id, double[] to, SeenWalls? seen = null) =>
        Make("move_door", id, ("to", Numbers(to)), Heights(seen), Hidden(seen));

    public static JsonObject MoveDoorSide(Guid id, string side, double[] to) =>
        Make("move_door_side", id, ("side", side), ("to", Numbers(to)));

    public static JsonObject OpenDoor(Guid id, double[] towards) => Make("open_door", id, ("towards", Flat(towards)));

    /// <summary>Draw a slab.</summary>
    public static JsonObject AddSlab(Guid id, JsonObject outline, JsonObject settings) =>
        Make("add_slab", id, ("outline", outline.DeepClone()), ("settings", settings.DeepClone()));

    /// <summary>The outline of a slab: a rectangle between two corners, with sides along a direction.</summary>
    public static JsonObject Rectangle(double[] from, double[] to, double[] along) => new()
    {
        ["kind"] = "rectangle",
        ["from"] = Flat(from),
        ["to"] = Flat(to),
        ["along"] = Flat(along),
    };

    /// <summary>The same, from one edge and a point on the opposite side.</summary>
    public static JsonObject RectangleOnEdge(double[] start, double[] end, double[] width) =>
        new() { ["kind"] = "edge", ["start"] = Flat(start), ["end"] = Flat(end), ["width"] = Flat(width) };

    /// <summary>The same, of any shape.</summary>
    public static JsonObject OutlineOf(JsonObject area) => new() { ["kind"] = "area", ["area"] = area.DeepClone() };

    /// <summary>An area in plan: the corners of its outer edge, and those of each hole.</summary>
    public static JsonObject Area(IReadOnlyList<double[][]> rings) => new()
    {
        ["boundary"] = Ring(rings[0]),
        ["holes"] = new JsonArray([.. rings.Skip(1).Select(Ring)]),
    };

    /// <param name="id">The slab.</param>
    /// <param name="ring">0 for its boundary, and from 1 for its holes.</param>
    /// <param name="corner">Which corner of it, from 0.</param>
    /// <param name="to">Where to.</param>
    public static JsonObject MoveSlabCorner(Guid id, int ring, int corner, double[] to) =>
        Make("move_slab_corner", id, ("ring", ring), ("corner", corner), ("to", Flat(to)));

    /// <summary>Make a slab larger or smaller by these areas.</summary>
    public static JsonObject ChangeArea(Guid id, bool isAdded, IEnumerable<JsonObject> areas) => Make(
        isAdded ? "add_to_slab" : "subtract_from_slab", id, ("areas", new JsonArray([.. areas.Select(a => a.DeepClone())])));

    /// <summary>Draw a section line.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="start">Its start.</param>
    /// <param name="end">Its end.</param>
    /// <param name="towards">A point on the side to look to, as far away as the depth. Null while that is not known.</param>
    /// <param name="settings">Its settings.</param>
    public static JsonObject AddSection(Guid id, double[] start, double[] end, double[]? towards, JsonObject settings) =>
        Make("add_section", id, ("start", Flat(start)), ("end", Flat(end)), ("towards", towards is null ? null : Flat(towards)),
            ("settings", settings.DeepClone()));

    public static JsonObject MoveSectionEnd(Guid id, string end, double[] to) =>
        Make("move_section_end", id, ("end", end), ("to", Flat(to)));

    public static JsonObject MoveSectionDepth(Guid id, double[] to) => Make("move_section_depth", id, ("to", Flat(to)));

    /// <summary>Turn the viewing direction of section lines around.</summary>
    public static JsonObject ReverseSections(IEnumerable<Guid> ids) => new() { ["do"] = "reverse_sections", ["ids"] = Ids(ids) };

    /// <summary>Give copies a reference of their own.</summary>
    public static JsonObject RenumberSections(IEnumerable<Guid> ids) => new() { ["do"] = "renumber_sections", ["ids"] = Ids(ids) };

    public static JsonObject Transform(IEnumerable<Guid> ids, JsonObject by) =>
        new() { ["do"] = "transform", ["ids"] = Ids(ids), ["by"] = by };

    public static JsonObject Delete(IEnumerable<Guid> ids) => new() { ["do"] = "delete", ["ids"] = Ids(ids) };

    /// <param name="records">What to put back.</param>
    /// <param name="removed">What to take away.</param>
    /// <param name="styles">The wall styles of the file, or null to keep those of the model.</param>
    /// <param name="slabStyles">The same for the slab styles.</param>
    public static JsonObject Restore(
        IReadOnlyCollection<ObjectRecord> records, IEnumerable<Guid> removed, StyleList? styles, StyleList? slabStyles)
    {
        JsonObject edit = new()
        {
            ["do"] = "restore",
            ["removed"] = Ids(removed),
            ["styles"] = styles is null ? null : Json(styles),
            ["slab_styles"] = slabStyles is null ? null : Json(slabStyles),
        };
        foreach ((string name, JsonNode? of) in ByKind(records))
        {
            edit[name] = of;
        }
        return edit;
    }

    /// <summary>The records as the core reads them.</summary>
    public static (string Name, JsonNode? Records)[] ByKind(IReadOnlyCollection<ObjectRecord> records)
    {
        JsonArray Of(params ObjectKind[] kinds) => new([.. records.Where(r => kinds.Contains(r.Kind)).Select(r => JsonNode.Parse(r.Text))]);
        return
        [
            ("walls", Of(ObjectKind.Wall)), ("doors", Of(ObjectKind.Door, ObjectKind.Opening)), ("slabs", Of(ObjectKind.Slab)),
            ("sections", Of(ObjectKind.Section)),
        ];
    }

    public static JsonObject AddStyle(LayerStyle style, ObjectKind kind = ObjectKind.Wall) =>
        new() { ["do"] = $"add_{StyleOf(kind)}", ["style"] = Json(style) };

    /// <summary>Give a style other layers or another name, also in every object that has it.</summary>
    public static JsonObject ChangeStyle(string name, LayerStyle style, ObjectKind kind = ObjectKind.Wall) =>
        new() { ["do"] = $"change_{StyleOf(kind)}", ["name"] = name, ["style"] = Json(style) };

    /// <summary>Let the objects on the levels that moved go along.</summary>
    public static JsonObject FollowLevels(LevelList before, LevelList after) =>
        new() { ["do"] = "follow_levels", ["before"] = Json(before), ["after"] = Json(after) };

    public static JsonObject DeleteStyle(string name, ObjectKind kind = ObjectKind.Wall) =>
        new() { ["do"] = $"delete_{StyleOf(kind)}", ["name"] = name };

    /// <summary>A value as the core reads it.</summary>
    public static JsonNode Json<T>(T value) => JsonSerializer.SerializeToNode(value, CoreSession.Names)!;

    /// <summary>Make restored walls later than all others, in the order of their originals.</summary>
    public static JsonObject DrawLast(IEnumerable<(Guid Original, Guid Copy)> copies) => new()
    {
        ["do"] = "draw_last",
        ["ids"] = new JsonArray([.. copies.Select(c => (JsonNode)Ids([c.Original, c.Copy]))]),
    };

    /// <summary>Make objects larger because the file got another unit and kept its numbers.</summary>
    public static IEnumerable<JsonObject> ChangeUnit(IEnumerable<(Guid Id, double Factor)> objects) => objects
        .Where(o => Math.Abs(o.Factor - 1) > 1e-9)
        .GroupBy(o => o.Factor, o => o.Id)
        .Select(g => new JsonObject { ["do"] = "change_unit", ["ids"] = Ids(g), ["factor"] = g.Key });

    public static (string, JsonNode?) Heights(SeenWalls? seen) => ("seen", seen?.Heights is { } heights ? Json(heights) : null);

    public static (string, JsonNode?) Hidden(SeenWalls? seen) => ("hidden", Ids(seen?.Hidden ?? []));

    public static JsonArray Ids(IEnumerable<Guid> ids) => new([.. ids.Select(i => (JsonNode)i.ToString())]);

    public static JsonArray Numbers(params double[] values) => new([.. values.Select(v => (JsonNode)v)]);

    /// <summary>How the core names the styles of walls and of slabs.</summary>
    private static string StyleOf(ObjectKind kind) => kind == ObjectKind.Slab ? "slab_style" : "style";

    private static JsonArray Ring(double[][] corners) => new([.. corners.Select(Flat)]);

    private static JsonArray Flat(double[] point) => Numbers(point[0], point[1]);

    private static JsonObject Make(string what, Guid id, params (string Name, JsonNode? Value)[] fields)
    {
        JsonObject edit = new() { ["do"] = what, ["id"] = id.ToString() };
        foreach ((string name, JsonNode? value) in fields)
        {
            edit[name] = value;
        }
        return edit;
    }
}