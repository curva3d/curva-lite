using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The edits of the core's interface. Distances are in metres.</summary>
internal static class Edits
{
    /// <summary>Draw a wall or a curtain wall.</summary>
    public static JsonObject AddWall(Guid id, double[] start, double[] end, JsonObject settings, ObjectKind kind = ObjectKind.Wall) =>
        Make($"add_{kind.Key()}", id, ("start", Flat(start)), ("end", Flat(end)), ("settings", settings.DeepClone()));

    /// <summary>Draw one wall, unless there is one on this line already: it could not be seen.</summary>
    public static JsonObject DrawWall(Guid id, double[] start, double[] end, JsonObject settings)
    {
        JsonObject edit = AddWall(id, start, end, settings);
        edit["refuse_double"] = true;
        return edit;
    }

    /// <summary>Place a door, an opening or a window, in a wall that is seen or in none.</summary>
    public static JsonObject AddDoor(
        ObjectKind kind, Guid id, double[] at, double[]? direction, double[]? opensTowards, JsonObject settings, SeenWalls? seen = null)
    {
        JsonObject edit = Make("add_door", id, ("kind", kind.Key()), ("at", Numbers(at)),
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
            ObjectKind.Roof => "change_roofs",
            ObjectKind.Column or ObjectKind.Beam => "change_members",
            ObjectKind.Section => "change_sections",
            ObjectKind.Stair => "change_stairs",
            ObjectKind.Railing => "change_railings",
            ObjectKind.CurtainWall => "change_curtain_walls",
            ObjectKind.Space => "change_spaces",
            ObjectKind.Tag => "change_tags",
            ObjectKind.Guide => "change_guides",
            ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation => "change_furniture",
            _ => "change_doors",
        },
        ["ids"] = Ids(ids),
        ["settings"] = new JsonObject { [setting] = value?.DeepClone() },
    };

    // A curtain wall is dragged like a wall.
    public static JsonObject MoveWallEnd(Guid id, string end, double[] to, ObjectKind kind = ObjectKind.Wall) =>
        Make($"move_{kind.Key()}_end", id, ("end", end), ("to", Flat(to)));

    public static JsonObject StretchWall(Guid id, string end, double[] to, ObjectKind kind = ObjectKind.Wall) =>
        Make($"stretch_{kind.Key()}", id, ("end", end), ("to", Flat(to)));

    public static JsonObject MoveWallTop(Guid id, double z, ObjectKind kind = ObjectKind.Wall) => Make($"move_{kind.Key()}_top", id, ("z", z));

    public static JsonObject MoveWallBottom(Guid id, double z, ObjectKind kind = ObjectKind.Wall) => Make($"move_{kind.Key()}_bottom", id, ("z", z));

    /// <summary>Move what is in a wall by a part of its width: the left, the centre or the right. By none, it moves by its own point.</summary>
    public static JsonObject MoveDoor(Guid id, double[] to, SeenWalls? seen = null, string? grip = null) =>
        Make("move_door", id, ("to", Numbers(to)), ("grip", grip), Heights(seen), Hidden(seen));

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

    /// <summary>The outline of a slab from corners in space, which may slope: its outer edge and then each hole.</summary>
    public static JsonObject Sloped(IReadOnlyList<double[][]> rings) => new()
    {
        ["kind"] = "sloped",
        ["rings"] = new JsonArray([.. rings.Select(r => new JsonArray([.. r.Select(p => new JsonArray([.. p.Select(v => JsonValue.Create(v))]))]))]),
    };

    /// <summary>An area in plan: the corners of its outer edge, and those of each hole.</summary>
    public static JsonObject Area(IReadOnlyList<double[][]> rings) => new()
    {
        ["boundary"] = Flats(rings[0]),
        ["holes"] = new JsonArray([.. rings.Skip(1).Select(Flats)]),
    };

    /// <param name="id">The slab.</param>
    /// <param name="ring">0 for its boundary, and from 1 for its holes, and so on for its other pieces.</param>
    /// <param name="corner">Which corner of it, from 0.</param>
    /// <param name="to">Where to.</param>
    public static JsonObject MoveSlabCorner(Guid id, int ring, int corner, double[] to) =>
        Make("move_slab_corner", id, ("ring", ring), ("corner", corner), ("to", Flat(to)));

    /// <summary>Make a roof from flat surfaces: one sloped slab for each face, each face given as its corners in metres.</summary>
    public static JsonObject AddRoofFromSurfaces(Guid id, IEnumerable<JsonArray> faces, JsonObject settings) =>
        Make("add_roof_from_surfaces", id, ("faces", new JsonArray([.. faces.Select(f => (JsonNode)f)])), ("settings", settings.DeepClone()));

    /// <summary>Explode a roof made from surfaces into one roof slab for each face. The roof stays.</summary>
    public static JsonObject ExplodeRoof(Guid id) => Make("explode_roof", id);

    /// <summary>Draw a roof between two corners, or from an edge and a width.</summary>
    public static JsonObject AddRoof(Guid id, JsonObject outline, JsonObject settings) =>
        Make("add_roof", id, ("outline", outline.DeepClone()), ("settings", settings.DeepClone()));

    /// <param name="id">The roof.</param>
    /// <param name="corner">Which corner of its rectangle, from 0.</param>
    /// <param name="to">Where to.</param>
    public static JsonObject MoveRoofCorner(Guid id, int corner, double[] to) =>
        Make("move_roof_corner", id, ("corner", corner), ("to", Flat(to)));

    /// <summary>Give a layer of roofs its own thickness, or with nothing that of the style again.</summary>
    public static JsonObject SetRoofLayer(IEnumerable<Guid> roofs, int layer, double? thickness) =>
        new() { ["do"] = "set_roof_layer", ["ids"] = Ids(roofs), ["layer"] = layer, ["thickness"] = thickness };

    /// <summary>Make slabs larger or smaller by these areas.</summary>
    public static JsonObject ChangeAreas(IEnumerable<Guid> slabs, bool isAdded, IEnumerable<JsonObject> areas) => new()
    {
        ["do"] = isAdded ? "add_to_slabs" : "subtract_from_slabs",
        ["ids"] = Ids(slabs),
        ["areas"] = new JsonArray([.. areas.Select(a => a.DeepClone())]),
    };

    /// <summary>Make roofs larger or smaller by these areas, where what is left is still a rectangle.</summary>
    public static JsonObject ChangeRoofAreas(IEnumerable<Guid> roofs, bool isAdded, IEnumerable<JsonObject> areas) => new()
    {
        ["do"] = isAdded ? "add_to_roofs" : "subtract_from_roofs",
        ["ids"] = Ids(roofs),
        ["areas"] = new JsonArray([.. areas.Select(a => a.DeepClone())]),
    };

    /// <summary>Give a layer of slabs its own thickness, or with nothing that of the style again.</summary>
    public static JsonObject SetSlabLayer(IEnumerable<Guid> slabs, int layer, double? thickness) =>
        new() { ["do"] = "set_slab_layer", ["ids"] = Ids(slabs), ["layer"] = layer, ["thickness"] = thickness };

    /// <summary>Draw a column at a point, or a beam between two. The elevation of the settings is measured from there.</summary>
    public static JsonObject AddMember(ObjectKind kind, Guid id, double[] start, double[]? end, JsonObject settings) => Make(
        "add_member", id, ("kind", kind == ObjectKind.Column ? "column" : "beam"), ("start", Numbers(start)),
        ("end", end is null ? null : Numbers(end)), ("settings", settings.DeepClone()));

    /// <summary>The size of the box of the shape that Rhino made: the size of the hole.</summary>
    public static JsonObject SetHoleBox(Guid id, double[] size, double[][]? outline) =>
        new()
        {
            ["do"] = "set_hole_box",
            ["id"] = id.ToString(),
            ["size"] = new JsonArray(size[0], size[1]),
            ["outline"] = outline is null ? null : new JsonArray([.. outline.Select(p => (JsonNode)new JsonArray(p[0], p[1]))]),
        };

    /// <summary>Give doors and windows values of their own for the inputs of their Grasshopper style.</summary>
    public static JsonObject SetDoorValues(IEnumerable<Guid> ids, JsonObject values) =>
        new() { ["do"] = "set_door_values", ["ids"] = Ids(ids), ["values"] = values.DeepClone() };

    /// <summary>Give columns values of their own for their Grasshopper style. A null takes one back to the style's.</summary>
    public static JsonObject SetMemberValues(IEnumerable<Guid> ids, JsonObject values) =>
        new() { ["do"] = "set_member_values", ["ids"] = Ids(ids), ["values"] = values.DeepClone() };

    /// <summary>The same for railings.</summary>
    public static JsonObject SetRailingValues(IEnumerable<Guid> ids, JsonObject values) =>
        new() { ["do"] = "set_railing_values", ["ids"] = Ids(ids), ["values"] = values.DeepClone() };

    /// <summary>The same for walls.</summary>
    public static JsonObject SetWallValues(IEnumerable<Guid> ids, JsonObject values) =>
        new() { ["do"] = "set_wall_values", ["ids"] = Ids(ids), ["values"] = values.DeepClone() };

    /// <summary>The same for curtain walls.</summary>
    public static JsonObject SetCurtainWallValues(IEnumerable<Guid> ids, JsonObject values) =>
        new() { ["do"] = "set_curtain_wall_values", ["ids"] = Ids(ids), ["values"] = values.DeepClone() };

    /// <summary>The same for furniture, elements and annotations.</summary>
    public static JsonObject SetFurnitureValues(IEnumerable<Guid> ids, JsonObject values) =>
        new() { ["do"] = "set_furniture_values", ["ids"] = Ids(ids), ["values"] = values.DeepClone() };

    /// <summary>Move an end of a beam, or a column by its point.</summary>
    public static JsonObject MoveMemberEnd(Guid id, string end, double[] to) =>
        Make("move_member_end", id, ("end", end), ("to", Numbers(to)));

    /// <summary>Make a beam or a column only longer or shorter. The top of a column is its end.</summary>
    public static JsonObject StretchMember(Guid id, string end, double[] to) =>
        Make("stretch_member", id, ("end", end), ("to", Numbers(to)));

    /// <summary>Draw a stair.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="foot">Where it starts. The elevation of the settings is measured from there.</param>
    /// <param name="turns">The points that were clicked after it, where each flight stops.</param>
    /// <param name="towards">Where the last flight goes to. Null is straight on.</param>
    /// <param name="levels">The levels of the file.</param>
    /// <param name="settings">Its settings. Without a height it goes up to the next level.</param>
    public static JsonObject AddStair(
        Guid id, double[] foot, IEnumerable<double[]> turns, double[]? towards, LevelList levels, JsonObject settings) => Make(
        "add_stair", id, ("start", Numbers(foot)), ("turns", Flats(turns)), ("towards", towards is null ? null : Flat(towards)),
        ("levels", Json(levels)), ("settings", settings.DeepClone()));

    /// <summary>Turn the flight of a stair that belongs to a point: 0 is the foot, then each turn, then the end.</summary>
    public static JsonObject MoveStairPoint(Guid id, int point, double[] to) =>
        Make("move_stair_point", id, ("point", point), ("to", Flat(to)));

    /// <summary>Draw a railing along these points. The elevation of the settings is measured from them.</summary>
    public static JsonObject AddRailing(Guid id, IEnumerable<double[]> points, JsonObject settings) => Make(
        "add_railing", id, ("points", new JsonArray([.. points.Select(p => Numbers(p))])), ("settings", settings.DeepClone()));

    /// <summary>Move a point of the path of a railing, from 0 at its start, also up or down.</summary>
    public static JsonObject MoveRailingPoint(Guid id, int point, double[] to) =>
        Make("move_railing_point", id, ("point", point), ("to", Numbers(to)));

    /// <summary>Cut the hole in a slab that keeps this height free above the steps of a stair.</summary>
    public static JsonObject SubtractStair(Guid slab, Guid stair, double freeHeight) =>
        Make("subtract_stair", slab, ("stair", stair.ToString()), ("free_height", freeHeight));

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
    /// <param name="styles">The styles of the file by their name in the core, or null to keep those of the model.</param>
    public static JsonObject Restore(
        IReadOnlyCollection<ObjectRecord> records, IEnumerable<Guid> removed, (string Name, JsonNode? Styles)[]? styles)
    {
        JsonObject edit = new() { ["do"] = "restore", ["removed"] = Ids(removed) };
        foreach ((string name, JsonNode? of) in ByKind(records).Concat(styles ?? []))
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
            ("walls", Of(ObjectKind.Wall)), ("doors", Of(ObjectKind.Door, ObjectKind.Opening, ObjectKind.Window)), ("slabs", Of(ObjectKind.Slab)), ("roofs", Of(ObjectKind.Roof)),
            ("members", Of(ObjectKind.Column, ObjectKind.Beam)), ("stairs", Of(ObjectKind.Stair)),
            ("railings", Of(ObjectKind.Railing)), ("curtain_walls", Of(ObjectKind.CurtainWall)), ("spaces", Of(ObjectKind.Space)), ("tags", Of(ObjectKind.Tag)),
            ("sections", Of(ObjectKind.Section)), ("guides", Of(ObjectKind.Guide)),
            ("furniture", Of(ObjectKind.Furniture, ObjectKind.Element, ObjectKind.Annotation)),
        ];
    }

    public static JsonObject AddStyle(IStyle style, ObjectKind kind = ObjectKind.Wall) =>
        new() { ["do"] = $"add_{StyleOf(kind)}", ["style"] = Json(style) };

    /// <summary>Give a style other layers or sizes or another name, also in every object that has it.</summary>
    public static JsonObject ChangeStyle(string name, IStyle style, ObjectKind kind = ObjectKind.Wall) =>
        WithKind(new() { ["do"] = $"change_{StyleOf(kind)}", ["name"] = name, ["style"] = Json(style) }, kind);

    /// <summary>Furniture, elements and annotations have styles of three kinds under one name, so an edit says which.</summary>
    private static JsonObject WithKind(JsonObject edit, ObjectKind kind)
    {
        if (kind is ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation)
        {
            edit["kind"] = kind.Key();
        }
        return edit;
    }

    /// <summary>Make every length of every style this many times larger.</summary>
    public static JsonObject ScaleStyles(double factor) => new() { ["do"] = "scale_styles", ["factor"] = factor };

    /// <summary>Let the objects on the levels that moved go along.</summary>
    public static JsonObject FollowLevels(LevelList before, LevelList after) =>
        new() { ["do"] = "follow_levels", ["before"] = Json(before), ["after"] = Json(after) };

    public static JsonObject DeleteStyle(string name, ObjectKind kind = ObjectKind.Wall)
    {
        JsonObject edit = WithKind(new() { ["do"] = $"delete_{StyleOf(kind)}", ["name"] = name }, kind);
        if (kind is ObjectKind.Column or ObjectKind.Beam)
        {
            edit["of"] = kind.Key();
        }
        WithKind(edit, kind);
        return edit;
    }

    /// <summary>A value as the core reads it.</summary>
    public static JsonNode Json(object value) => JsonSerializer.SerializeToNode(value, value.GetType(), CoreSession.Names)!;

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

    /// <summary>How the core names a style. One of columns or beams says itself what it is for.</summary>
    private static string StyleOf(ObjectKind kind) => kind switch
    {
        ObjectKind.Slab => "slab_style",
        ObjectKind.Roof => "roof_style",
        ObjectKind.Column or ObjectKind.Beam => "profile_style",
        ObjectKind.Window => "window_style",
        ObjectKind.Door => "door_style",
        ObjectKind.Opening => "opening_style",
        ObjectKind.Stair => "stair_style",
        ObjectKind.Railing => "railing_style",
        ObjectKind.CurtainWall => "curtain_wall_style",
        ObjectKind.Space => "space_style",
        ObjectKind.Tag => "tag_style",
        ObjectKind.Table => "table_style",
        ObjectKind.Guide => "guide_style",
        ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation => "furniture_style",
        ObjectKind.OpeningElevation => "opening_elevation_style",
        ObjectKind.OwnProfile => "own_profile_style",
        _ => "style",
    };

    /// <summary>Points in plan.</summary>
    public static JsonArray Flats(IEnumerable<double[]> points) => new([.. points.Select(Flat)]);

    public static JsonArray Flat(double[] point) => Numbers(point[0], point[1]);

    public static JsonObject Make(string what, Guid id, params (string Name, JsonNode? Value)[] fields)
    {
        JsonObject edit = new() { ["do"] = what, ["id"] = id.ToString() };
        foreach ((string name, JsonNode? value) in fields)
        {
            edit[name] = value;
        }
        return edit;
    }
}