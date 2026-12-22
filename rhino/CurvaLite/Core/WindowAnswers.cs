using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A window style. Its leaves are in order from the start of the wall to its end, by the names that the core has for how they open.</summary>
internal sealed record WindowStyle(
    string Name, double Width, double Height, string[] Leaves, double FrameWidth, double FrameDepth, string FrameMaterial,
    double LeafWidth, double LeafDepth, double GlassThickness, int BarRows, int BarColumns, double BarWidth,
    bool InteriorSill, bool ExteriorSill, double SillProjection, bool Handle = false, double HandleHeight = 0,
    double[][]? Shape = null, string HandleKind = "lever", string HandlePlate = "none", string HandlePlateDirection = "upright",
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] BlockSource? Blocks = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] NamedSize[]? Sizes = null) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    /// <summary><c>middle</c> or <c>top</c> of the leaf; none is the bottom, where 0 is the middle.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HandleFrom { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The window styles of a file, as they are saved in it.</summary>
internal sealed record WindowStyleList(int Version, WindowStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>What a window style can be made of.</summary>
internal sealed record WindowChoices(ProfileChoice[] Materials);
