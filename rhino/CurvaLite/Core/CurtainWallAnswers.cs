using System.Text.Json;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>
/// A curtain wall style. The cells are as near to their width as they can be. A spandrel is the closed part at the bottom of a
/// storey; a height of zero is none. The members that run through are those that do not stop where they meet the others.
/// </summary>
/// <summary>The supports behind the panels. The turn is in degrees.</summary>
internal sealed record CurtainWallSupports(double Spacing, bool Ends, double Offset, double Width, double Depth, double Turn)
{
    /// <summary>What a style starts with when its supports are switched on.</summary>
    public static readonly CurtainWallSupports Starting = new(1.2, false, 0.2, 0.05, 0.15, 0);
}

/// <summary>A curtain wall style cut into parts, one above the other or side by side, each with cells of its own.</summary>
internal sealed record CurtainWallSplit(bool Stacked, CurtainWallPart[] Parts);

/// <summary>One part of a split: its size and the width its cells are nearest to. The last part is what is left.</summary>
internal sealed record CurtainWallPart(CurtainWallPartSize Size, double CellWidth);

/// <summary>How the cells are counted, across the curtain wall and up it. A direction left out keeps its default.</summary>
internal sealed record CurtainWallGrid(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CurtainWallDivide? Across = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CurtainWallDivide? Up = null);

/// <summary>One way to divide: a fixed number of cells, or cells of a fixed size with the place they start from.</summary>
internal sealed record CurtainWallDivide(
    string By,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Number = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Size = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? From = null);

/// <summary>The width and depth of one profile of the frame.</summary>
internal sealed record CurtainWallProfile(double Width, double Depth);

/// <summary>The frame round the edge: whether it is there, and its top and bottom and side profiles.</summary>
internal sealed record CurtainWallFrame(bool On, CurtainWallProfile TopAndBottom, CurtainWallProfile Sides);

/// <summary>The turn of the mullions and of the transoms, in degrees.</summary>
internal sealed record CurtainWallTurns(double Mullion, double Transom);

/// <summary>A percentage of the whole, or a length, whichever is not null.</summary>
internal sealed record CurtainWallPartSize(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Percent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Length);

internal sealed record CurtainWallStyle(
    string Name, double Height, double CellWidth, double StoreyHeight, double SpandrelHeight, double MullionWidth, double MullionDepth,
    double TransomWidth, double TransomDepth, bool MullionCaps, bool TransomCaps, double CapDepth, double GlassThickness,
    double GlassGap, string Through, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CurtainWallSplit? Split = null) : IStyle
{
    /// <summary>Upright members behind the panels, or null for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CurtainWallSupports? Supports { get; init; }

    /// <summary>How the core names the members that can run through.</summary>
    public const string Mullions = "mullions", Transoms = "transoms";

    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };

    /// <summary>How its cells are counted by a number or a size. Null for the module across and the storeys up.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CurtainWallGrid? Grid { get; init; }

    /// <summary>The frame round the edge, or null for the members of the mullions and transoms as before.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CurtainWallFrame? Frame { get; init; }

    /// <summary>The turn of the mullions and the transoms in degrees, or null for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CurtainWallTurns? Turns { get; init; }
}

/// <summary>The curtain wall styles of a file, as they are saved in it.</summary>
internal sealed record CurtainWallStyleList(int Version, CurtainWallStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>A curtain wall that changed. It is <c>Scale</c> times larger than its parts say; the other sizes are real ones.</summary>
internal sealed record ChangedCurtainWall(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, SolidPart[] Parts, int[] OwnMaterials, double Length, double Area, double Thickness,
    double Volume, WallHandles Handles)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}
