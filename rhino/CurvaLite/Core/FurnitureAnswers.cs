using System.Text.Json;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>The blocks of a file that draw an object: one for the model, one for plans. Each is null when it is not used.</summary>
internal sealed record BlockSource(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Model = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Plan = null)
{
    public bool IsEmpty => Model is null && Plan is null;
}

/// <summary>
/// A style of furniture, elements or annotations. <c>Size</c> is that of the outline at scale 1, and <c>Origin</c> is where its
/// lower left corner at the bottom lies from the base point of the block.
/// </summary>
internal sealed record FurnitureStyle(string Of, string Name, double[] Size, double[] Origin, BlockSource Blocks) : IStyle
{
    /// <summary>The Grasshopper definition that makes the shape. There are no blocks then.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Gh.GhStyle? Grasshopper { get; init; }

    public IStyle Named(string name) => this with { Name = name };

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The styles of furniture, of elements or of annotations of a file, as they are saved in it.</summary>
internal sealed record FurnitureStyleList(int Version, FurnitureStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>
/// A furniture, element or annotation that changed. Its frame is at the base point of its block. The block is <c>Scale</c>
/// times larger than it was drawn, in x, y and z. The lines are the box around its outline, in the frame.
/// </summary>
internal sealed record ChangedFurniture(
    JsonElement Record, Frame Frame, bool ShapeChanged, BlockSource Blocks, double[] Scale, double[][][] Lines, double[] Size,
    double Volume, double[] Point)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }

    /// <summary>How to run its Grasshopper definition. Rhino makes the shape then, and there are no blocks.</summary>
    public Gh.GhRun? Grasshopper { get; init; }
}

/// <summary>The edits of furniture, elements and annotations. Distances are in metres.</summary>
internal static class FurnitureEdits
{
    /// <summary>Place one. Its kind says what it is: <c>furniture</c>, <c>element</c> or <c>annotation</c>.</summary>
    public static System.Text.Json.Nodes.JsonObject Add(ObjectKind kind, Guid id, double[] at, System.Text.Json.Nodes.JsonObject settings) =>
        Edits.Make("add_furniture", id, ("kind", kind.Key()), ("point", Edits.Numbers(at)), ("settings", settings.DeepClone()));

    /// <summary>Make a style.</summary>
    public static System.Text.Json.Nodes.JsonObject AddStyle(FurnitureStyle style) =>
        new() { ["do"] = "add_furniture_style", ["style"] = Edits.Json(style) };
}
