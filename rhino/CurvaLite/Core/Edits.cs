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
    public static JsonObject Restore(IReadOnlyCollection<ObjectRecord> records, IEnumerable<Guid> removed, StyleList? styles) => new()
    {
        ["do"] = "restore",
        ["walls"] = Walls(records),
        ["doors"] = Doors(records),
        ["sections"] = Sections(records),
        ["removed"] = Ids(removed),
        ["styles"] = styles is null ? null : Json(styles),
    };

    public static JsonObject AddStyle(WallStyle style) => new() { ["do"] = "add_style", ["style"] = Json(style) };

    /// <summary>Give a wall style other layers or another name, also in every wall that has it.</summary>
    public static JsonObject ChangeStyle(string name, WallStyle style) =>
        new() { ["do"] = "change_style", ["name"] = name, ["style"] = Json(style) };

    /// <summary>Let the objects on the levels that moved go along.</summary>
    public static JsonObject FollowLevels(LevelList before, LevelList after) =>
        new() { ["do"] = "follow_levels", ["before"] = Json(before), ["after"] = Json(after) };

    public static JsonObject DeleteStyle(string name) => new() { ["do"] = "delete_style", ["name"] = name };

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

    public static JsonArray Walls(IEnumerable<ObjectRecord> records) => Records(records.Where(r => r.Kind == ObjectKind.Wall));

    /// <summary>The doors and openings.</summary>
    public static JsonArray Doors(IEnumerable<ObjectRecord> records) =>
        Records(records.Where(r => r.Kind is ObjectKind.Door or ObjectKind.Opening));

    public static JsonArray Sections(IEnumerable<ObjectRecord> records) => Records(records.Where(r => r.Kind == ObjectKind.Section));

    public static (string, JsonNode?) Heights(SeenWalls? seen) => ("seen", seen?.Heights is { } heights ? Json(heights) : null);

    public static (string, JsonNode?) Hidden(SeenWalls? seen) => ("hidden", Ids(seen?.Hidden ?? []));

    public static JsonArray Ids(IEnumerable<Guid> ids) => new([.. ids.Select(i => (JsonNode)i.ToString())]);

    public static JsonArray Numbers(params double[] values) => new([.. values.Select(v => (JsonNode)v)]);

    private static JsonArray Records(IEnumerable<ObjectRecord> records) => new([.. records.Select(r => JsonNode.Parse(r.Text))]);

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