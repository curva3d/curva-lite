using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>
/// What the window for several levels says. Lengths are in metres. The starting values are those of
/// <c>docs/behaviour/36</c>.
/// </summary>
internal sealed record AddLevelsWindowValues(
    Guid Building,
    Guid? Parent = null,
    int Count = 1,
    string NameFormat = "Floor %<startNumber>%",
    long FirstNumber = 1,
    double Height = 3.0,
    double CutPlaneHeight = 1.4,
    double TopOffset = -0.35,
    double BottomOffset = -0.05,
    bool IsDown = false,
    double StartElevation = 0)
{
    /// <summary>The ids for the new levels, one for each, made once.</summary>
    public Guid[] Ids { get; init; } = [];

    /// <summary>The same values with new ids for as many levels as there are.</summary>
    public AddLevelsWindowValues WithIds() => this with { Ids = [.. Enumerable.Range(0, Math.Clamp(Count, 0, 200)).Select(_ => Guid.NewGuid())] };

    /// <summary>The request for the list of names and elevations, or the change itself.</summary>
    public JsonObject ToJson()
    {
        JsonObject window = new()
        {
            ["building"] = Building.ToString(),
            ["ids"] = new JsonArray([.. Ids.Select(i => (JsonNode)i.ToString())]),
            ["name_format"] = NameFormat,
            ["first_number"] = FirstNumber,
            ["height"] = Height,
            ["cut_plane_height"] = CutPlaneHeight,
            ["top_offset"] = TopOffset,
            ["bottom_offset"] = BottomOffset,
            ["direction"] = IsDown ? "down" : "up",
            ["start_elevation"] = StartElevation,
        };
        if (Parent is { } parent)
        {
            window["parent"] = parent.ToString();
        }
        return window;
    }

    /// <summary>The change of the list.</summary>
    public JsonObject ToEdit()
    {
        JsonObject edit = ToJson();
        edit["do"] = "add_levels";
        return edit;
    }
}
