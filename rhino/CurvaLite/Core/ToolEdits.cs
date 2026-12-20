using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The edits of the edit tools: flip, split, another path, fillet, extend and unextend. Distances are in metres.</summary>
internal static class ToolEdits
{
    public static JsonObject Flip(IEnumerable<Guid> ids) => new() { ["do"] = "flip", ["ids"] = Edits.Ids(ids) };

    /// <summary>Divide one object at points near its path. The new parts get the ids, which must be as many as the points.</summary>
    public static JsonObject Split(Guid id, IEnumerable<double[]> at, IEnumerable<Guid> newIds) => new()
    {
        ["do"] = "split",
        ["id"] = id.ToString(),
        ["at"] = Edits.Flats(at),
        ["new_ids"] = Edits.Ids(newIds),
    };

    /// <summary>Divide a slab along a line of straight pieces. It goes on straight past both ends.</summary>
    public static JsonObject SplitSlab(Guid id, IEnumerable<double[]> line, Guid newId) => new()
    {
        ["do"] = "split_slab",
        ["id"] = id.ToString(),
        ["line"] = Edits.Flats(line),
        ["new_id"] = newId.ToString(),
    };

    public static JsonObject SetPath(Guid id, IEnumerable<double[]> path) => new()
    {
        ["do"] = "set_path",
        ["id"] = id.ToString(),
        ["path"] = new JsonArray([.. path.Select(p => (JsonNode)Edits.Numbers(p))]),
    };

    public static JsonObject Fillet(Guid first, Guid second, double[] nearFirst, double[] nearSecond, double radius, bool join, bool trim) => new()
    {
        ["do"] = "fillet",
        ["first"] = first.ToString(),
        ["second"] = second.ToString(),
        ["near_first"] = Edits.Numbers(nearFirst),
        ["near_second"] = Edits.Numbers(nearSecond),
        ["radius"] = radius,
        ["join"] = join,
        ["trim"] = trim,
    };

    /// <param name="side">"top" or "bottom".</param>
    /// <param name="to">The slabs.</param>
    /// <param name="faces">Level faces of other things, such as plain Rhino surfaces.</param>
    public static JsonObject Extend(IEnumerable<Guid> ids, string side, IEnumerable<Guid> to, IEnumerable<ReachFace>? faces = null) => new()
    {
        ["do"] = "extend",
        ["ids"] = Edits.Ids(ids),
        ["side"] = side,
        ["to"] = Edits.Ids(to),
        ["faces"] = new JsonArray([.. (faces ?? []).Select(f => f.ToJson())]),
    };

    /// <summary>Say what the faces of these objects are now: they moved, changed or went.</summary>
    public static JsonObject UpdateReach(IEnumerable<Guid> objects, IEnumerable<ReachFace> faces) => new()
    {
        ["do"] = "update_reach",
        ["objects"] = Edits.Ids(objects),
        ["faces"] = new JsonArray([.. faces.Select(f => f.ToJson())]),
    };

    /// <summary>Give a layer of walls their own thickness in metres, or the one of the style again.</summary>
    public static JsonObject SetWallLayer(IEnumerable<Guid> walls, int layer, double? thickness) => new()
    {
        ["do"] = "set_wall_layer",
        ["ids"] = Edits.Ids(walls),
        ["layer"] = layer,
        ["thickness"] = thickness,
    };

    /// <param name="to">The slabs to let go of, or null for all.</param>
    public static JsonObject Unextend(IEnumerable<Guid> ids, IEnumerable<Guid>? to) =>
        new() { ["do"] = "unextend", ["ids"] = Edits.Ids(ids), ["to"] = to is null ? null : Edits.Ids(to) };
}

/// <summary>A level face of a plain Rhino surface or solid that a wall reaches, in metres.</summary>
/// <param name="Object">The Rhino object it is a face of.</param>
/// <param name="Side">"top" for the underside of something above, "bottom" for the top of something below.</param>
/// <param name="Z">Its height.</param>
/// <param name="Boundary">Its outline in plan.</param>
/// <param name="Holes">The holes in it.</param>
internal sealed record ReachFace(Guid Object, string Side, double Z, double[][] Boundary, double[][][] Holes)
{
    public JsonObject ToJson() => new()
    {
        ["id"] = Object.ToString(),
        ["side"] = Side,
        ["z"] = Z,
        ["boundary"] = Edits.Flats(Boundary),
        ["holes"] = new JsonArray([.. Holes.Select(Edits.Flats)]),
    };
}
