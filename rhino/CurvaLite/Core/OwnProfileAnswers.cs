using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>
/// An outline of the user that columns and beams can take as their profile. The corners are in metres, across and then up, in
/// order; each hole has its own.
/// </summary>
internal sealed record OwnProfile(string Name, double[][] Outer) : IStyle
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][][]? Holes { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    /// <summary>Its width and its depth, in metres.</summary>
    public (double Width, double Depth) Size()
    {
        double[] x = [.. Outer.Select(p => p[0])], y = [.. Outer.Select(p => p[1])];
        return (x.Max() - x.Min(), y.Max() - y.Min());
    }

    public IStyle Named(string name) => this with { Name = name };

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The own profiles of a file, as they are saved in it.</summary>
internal sealed record OwnProfileList(int Version, OwnProfile[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}
