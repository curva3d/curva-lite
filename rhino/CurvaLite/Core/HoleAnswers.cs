using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A size of a style, with a name such as <c>70 x 200</c>.</summary>
internal sealed record NamedSize(string Name, double Width, double Height);

/// <summary>What a style goes into. The others are not noticed while placing.</summary>
internal sealed record GoesInto(bool Walls, bool CurtainWalls, bool Slabs, bool Roofs);

/// <summary>A door style.</summary>
internal sealed record DoorStyle(
    string Name, NamedSize[] Sizes, GoesInto GoesInto, double FrameWidth, double? FrameDepth, double StopWidth, double LeafThickness,
    bool Handle, double HandleHeight) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    /// <summary>Blocks that draw it instead of its parts.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BlockSource? Blocks { get; init; }

    /// <summary>How deep the stop is, or none for OPO's own.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? StopDepth { get; init; }

    /// <summary>From the inner edge of the frame to the middle of the handle, or none for OPO's own.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? HandleEdge { get; init; }

    /// <summary><c>both</c>, <c>interior</c> or <c>exterior</c>; none is both.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HandleSide { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HandleKind { get; init; }

    /// <summary><c>bottom</c>, <c>middle</c> or <c>top</c> of the leaf; none is the floor.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HandleFrom { get; init; }

    /// <summary>True when the leaf opens the other way than the object says; none is not.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InvertOpening { get; init; }

    /// <summary>False when the frame has been deleted; none is true.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Frame { get; init; }

    /// <summary><c>centre</c> or <c>exterior</c>: where the leaf stands in the frame; none is the interior side.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LeafPlace { get; init; }

    /// <summary><c>sliding</c> for a sliding door; none is swing, as older files have it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Opening { get; init; }


    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HandlePlate { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HandlePlateDirection { get; init; }

    /// <summary>The definition that makes its shape, for a door made from a Grasshopper file.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Gh.GhStyle? Grasshopper { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The door styles of a file, as they are saved in it.</summary>
internal sealed record DoorStyleList(int Version, DoorStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>An opening style.</summary>
internal sealed record OpeningStyle(string Name, NamedSize[] Sizes, GoesInto GoesInto) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    /// <summary>Blocks that draw it instead of its parts.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BlockSource? Blocks { get; init; }

    /// <summary>The corners of the hole across and up, in metres, when it is not a rectangle.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][]? Shape { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The opening styles of a file, as they are saved in it.</summary>
internal sealed record OpeningStyleList(int Version, OpeningStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}
