using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The changes of the list of buildings and levels. Distances are in metres.</summary>
internal static class LevelEdits
{
    /// <summary>A new building with one level.</summary>
    public static JsonObject AddBuilding(Guid id) => Make("add_building", id, "level", Guid.NewGuid().ToString());

    /// <summary>A new level above the highest one of a building.</summary>
    public static JsonObject AddLevel(Guid id, Guid building) => Make("add_level", id, "building", building.ToString());

    /// <param name="id">The building.</param>
    /// <param name="what"><c>name</c> or <c>elevation</c>.</param>
    /// <param name="value">Its new value.</param>
    public static JsonObject ChangeBuilding(Guid id, string what, JsonNode value) => Make("change_building", id, what, value);

    /// <param name="id">The level.</param>
    /// <param name="what"><c>name</c>, <c>elevation</c>, <c>height</c>, <c>cut_plane_height</c> or <c>linked</c>, <c>top_offset</c> or <c>bottom_offset</c>.</param>
    /// <param name="value">Its new value.</param>
    public static JsonObject ChangeLevel(Guid id, string what, JsonNode value) => Make("change_level", id, what, value);

    /// <summary>A copy of a building: the id of the new one, then one for each level, from the lowest.</summary>
    public static JsonObject DuplicateBuilding(Guid id, IEnumerable<Guid> ids) => WithIds("duplicate_building", id, ids);

    /// <summary>A copy of a level: the id of the new one, then one for each level inside it, from the lowest.</summary>
    public static JsonObject DuplicateLevel(Guid id, IEnumerable<Guid> ids) => WithIds("duplicate_level", id, ids);

    /// <summary>A sub-level inside a level or another sub-level.</summary>
    public static JsonObject AddSubLevel(Guid id, Guid parent) => Make("add_sub_level", id, "parent", parent.ToString());

    /// <summary>The outline of a building, as corners in metres from zero, or null for none.</summary>
    public static JsonObject SetBoundary(Guid building, IEnumerable<double[]>? corners) =>
        Make("set_boundary", building, "boundary", corners is null ? null : new JsonArray([.. corners.Select(c => (JsonNode)new JsonArray(c[0], c[1]))]));

    /// <summary>Several levels at once, or sub-levels when there is a parent. Every length is in metres.</summary>
    public static JsonObject AddLevels(AddLevelsWindowValues v) => v.ToEdit();

    public static JsonObject DeleteBuilding(Guid id) => Make("delete_building", id);

    public static JsonObject DeleteLevel(Guid id) => Make("delete_level", id);

    private static JsonObject WithIds(string what, Guid id, IEnumerable<Guid> ids)
    {
        JsonObject edit = Make(what, id);
        edit["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i.ToString())]);
        return edit;
    }

    private static JsonObject Make(string what, Guid id, string? field = null, JsonNode? value = null)
    {
        JsonObject edit = new() { ["do"] = what, ["id"] = id.ToString() };
        if (field is not null)
        {
            edit[field] = value;
        }
        return edit;
    }
}
