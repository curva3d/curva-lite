using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The changes of what a view shows of the levels.</summary>
internal static class ViewEdits
{
    /// <summary>Hide a level. When it is current, the one below it becomes current.</summary>
    public static JsonObject Hide(Guid level) => Make("hide", level);

    public static JsonObject Show(Guid level) => Make("show", level);

    /// <summary>Make a level current, and show it and the levels above it in its building.</summary>
    public static JsonObject MakeCurrent(Guid level) => Make("make_current", level);

    /// <summary>Show only this level and make it current.</summary>
    public static JsonObject Isolate(Guid level) => Make("isolate", level);

    /// <summary>Show all levels of a building again.</summary>
    public static JsonObject ShowBuilding(Guid building) => Make("show_building", building);

    /// <summary>Show one building and nothing around it. It needs a boundary.</summary>
    public static JsonObject IsolateBuilding(Guid building) => Make("isolate_building", building);

    /// <summary>Show or hide what is outside the boundaries of all buildings.</summary>
    public static JsonObject Environment(bool isShown) => new() { ["do"] = "environment", ["shown"] = isShown };

    /// <summary>Show everything, without a cut.</summary>
    public static JsonObject ShowAll() => new() { ["do"] = "show_all" };

    private static JsonObject Make(string what, Guid level) => new() { ["do"] = what, ["id"] = level.ToString() };
}
