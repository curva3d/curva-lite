namespace CurvaLite.Core;

/// <summary>A style of opening elevations: the colours (<c>#rrggbb</c>, or empty for the layer's) and print widths (mm, 0 for the usual) of its lines.</summary>
internal sealed record ElevationStyle(
    string Name, double TextHeight, string CutColour, string BeyondColour, string SymbolColour, string DimensionColour,
    double CutWidth, double BeyondWidth, double SymbolWidth, double DimensionWidth) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The styles of opening elevations in a file, as they are saved in it.</summary>
internal sealed record ElevationStyleList(int Version, ElevationStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}
