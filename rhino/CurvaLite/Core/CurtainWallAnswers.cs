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

    /// <summary>The Grasshopper definition that makes the curtain wall along its line.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Gh.GhStyle? Grasshopper { get; init; }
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

    /// <summary>How to run its Grasshopper definition. Rhino makes the shape then, and there are no parts.</summary>
    public Gh.GhRun? Grasshopper { get; init; }
}
