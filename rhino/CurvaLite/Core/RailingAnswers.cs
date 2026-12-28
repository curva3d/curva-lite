using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A railing style. Without a top rail, <c>TopRail</c> is null; otherwise it is the rail's diameter.</summary>
internal sealed record RailingStyle(
    string Name, double Height, double? TopRail, double PostSpacing, double PostSize, string Infill, double ClearGap,
    double InfillDiameter, double BottomGap, double PanelThickness = 0.012) : IStyle
{
    /// <summary>How the core names the kinds of infill.</summary>
    public const string Balusters = "balusters", Bars = "bars", Glass = "glass", Mesh = "mesh";

    /// <summary>
    /// The parts of the style, when it is a list of its own. They are kept as they were read, with every field of each part,
    /// so that a part's attributes, profile and location come back as saved; the list is only changed where the user changes it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonArray? Parts { get; init; }

    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The railing styles of a file, as they are saved in it.</summary>
internal sealed record RailingStyleList(int Version, RailingStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>
/// A railing that changed. It is <c>Scale</c> times larger than its parts say; the other sizes are real ones. The points are
/// those of its path.
/// </summary>
internal sealed record ChangedRailing(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, SolidPart[] Parts, double Length, double Volume, double[][] Points)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}
