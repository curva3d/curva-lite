using System.Text.Json;

namespace CurvaLite.Core;

/// <summary>A railing style. Without a top rail, <c>TopRail</c> is null; otherwise it is the rail's diameter.</summary>
internal sealed record RailingStyle(
    string Name, double Height, double? TopRail, double PostSpacing, double PostSize, string Infill, double ClearGap,
    double InfillDiameter, double BottomGap) : IStyle
{
    /// <summary>How the core names the kinds of infill.</summary>
    public const string Balusters = "balusters", Bars = "bars";

    public IStyle Named(string name) => this with { Name = name };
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
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, SolidPart[] Parts, double Length, double Volume, double[][] Points);
