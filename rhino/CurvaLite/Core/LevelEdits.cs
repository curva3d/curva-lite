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
    /// <param name="what"><c>name</c>, <c>elevation</c>, <c>height</c>, <c>cut_plane_height</c> or <c>linked</c>.</param>
    /// <param name="value">Its new value.</param>
    public static JsonObject ChangeLevel(Guid id, string what, JsonNode value) => Make("change_level", id, what, value);

    public static JsonObject DeleteBuilding(Guid id) => Make("delete_building", id);

    public static JsonObject DeleteLevel(Guid id) => Make("delete_level", id);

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
