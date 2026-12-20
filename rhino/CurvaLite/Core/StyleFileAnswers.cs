using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>A layer that styles name, with what Rhino needs to make it again in another file.</summary>
internal sealed record CarriedLayer(string Name, string? Colour, bool Visible, string? PrintColour, double? PrintWidth);

/// <summary>A render material that styles name.</summary>
internal sealed record CarriedMaterial(string Name, string? Colour, double Transparency);

/// <summary>What taking the styles of a file into a kind of object did, or would do.</summary>
internal sealed record ImportedStyles(string[] Added, string[] Same, string[][] Renamed);

/// <summary>What a file of styles has and what taking from it does.</summary>
internal sealed record StylesPlan(
    Dictionary<string, string[]> Contents, Dictionary<string, ImportedStyles> Kinds, string[] Unknown,
    CarriedLayer[] Layers, CarriedMaterial[] Materials, string[] Notes);

/// <summary>The answer to a request about a file of styles.</summary>
internal sealed record StylesFilePlan(StylesPlan Plan, string Text);

/// <summary>A file of styles that was written.</summary>
internal sealed record StylesText(string Text, string[]? Kinds);

internal sealed partial class CoreSession
{
    /// <summary>The names of the styles of each kind in the model, by the core's name for the kind.</summary>
    public Dictionary<string, string[]> StylesContents() => Read<Dictionary<string, string[]>>("styles_contents");

    /// <summary>What the file has, and what taking the chosen styles would do. Nothing changes.</summary>
    /// <param name="text">The text of the file.</param>
    /// <param name="only">Which styles, or null for all.</param>
    /// <exception cref="CoreException">The file is damaged or newer.</exception>
    public StylesFilePlan StylesPlan(string text, JsonObject? only) =>
        Read<StylesFilePlan>("styles_plan", ("text", text), ("only", only?.DeepClone() ?? new JsonObject()));

    /// <summary>The text of a file with the chosen styles, and the definitions of the layers and materials they name.</summary>
    public StylesText StylesExport(JsonObject? only, IEnumerable<CarriedLayer> layers, IEnumerable<CarriedMaterial> materials) =>
        Read<StylesText>("styles_export", ("only", only?.DeepClone() ?? new JsonObject()), ("layers", JsonSerializer.SerializeToNode(layers.ToArray(), Names)),
            ("materials", JsonSerializer.SerializeToNode(materials.ToArray(), Names)));

    /// <summary>The file of the styles that a new file has.</summary>
    public static string StartingStyles() => NativeCore.Call(new JsonObject { ["do"] = "styles_starting" }).Deserialize<StylesText>(Names)!.Text;

    /// <summary>A file made of the saved lists of a Rhino file, by the core's name for the kind.</summary>
    public static string StylesFromLists(Dictionary<string, string?> lists, IEnumerable<CarriedLayer> layers, IEnumerable<CarriedMaterial> materials) =>
        NativeCore.Call(new JsonObject
        {
            ["do"] = "styles_from_lists",
            ["lists"] = JsonSerializer.SerializeToNode(lists, Names),
            ["layers"] = JsonSerializer.SerializeToNode(layers.ToArray(), Names),
            ["materials"] = JsonSerializer.SerializeToNode(materials.ToArray(), Names),
        }).Deserialize<StylesText>(Names)!.Text;

    /// <summary>The edit that takes styles from the text of a file.</summary>
    public static JsonObject ImportStyles(string text, JsonObject? only) => new() { ["do"] = "import_styles", ["text"] = text, ["only"] = only?.DeepClone() ?? new JsonObject() };
}
