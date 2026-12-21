using System.Text.Json;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A style of any kind of object.</summary>
internal interface IStyle
{
    string Name { get; }

    /// <summary>How its objects look, or null when that is as they say themselves.</summary>
    StyleAttributes? Attributes { get; }

    /// <summary>The same style with another name.</summary>
    IStyle Named(string name);

    /// <summary>The same style with other attributes.</summary>
    IStyle Looking(StyleAttributes attributes);
}

/// <summary>The styles of one kind of object, as they are saved in a file.</summary>
internal interface IStyleList
{
    IReadOnlyList<IStyle> All { get; }
}

/// <summary>A profile with its sizes. Which of them its kind uses is for the core to say.</summary>
internal sealed record Profile(string Kind, double Width, double Depth, double WebThickness, double FlangeThickness, double WallThickness);

/// <summary>A named size of a style of columns or beams, and the name of the steel section that it was taken from.</summary>
internal sealed record ProfileSize(string Name, double Width, double Depth, double WebThickness, double FlangeThickness, double WallThickness,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Section = null);

/// <summary>A style of columns or beams. Only a column style has a height.</summary>
internal sealed record ProfileStyle(
    string Of, string Name, Profile Profile, string Material,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Height,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Section = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] BlockSource? Blocks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OwnProfile? Own = null) : IStyle
{
    /// <summary>The thickness of the coating around a column, in metres, or null for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Coating { get; init; }

    public IStyle Named(string name) => this with { Name = name };

    /// <summary>Its sizes, or null when it has only that of its profile.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProfileSize[]? Sizes { get; init; }

    /// <summary>Its sizes, at least one. A style without a list has one that the core calls <c>Default</c>.</summary>
    [JsonIgnore]
    public ProfileSize[] AllSizes => Sizes is { Length: > 0 } all ? all
        : [new("Default", Profile.Width, Profile.Depth, Profile.WebThickness, Profile.FlangeThickness, Profile.WallThickness, Section)];

    /// <summary>The same style with these sizes. The first one is also that of the profile.</summary>
    public ProfileStyle WithSizes(ProfileSize[] sizes)
    {
        (_, double width, double depth, double web, double flange, double wall, string? section) = sizes[0];
        return this with { Sizes = sizes, Section = section, Profile = new(Profile.Kind, width, depth, web, flange, wall) };
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    /// <summary>The definition that makes the shape, for a style made from a Grasshopper file.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Gh.GhStyle? Grasshopper { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The column styles or the beam styles of a file, as they are saved in it.</summary>
internal sealed record ProfileList(int Version, ProfileStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>A steel section by name, with the sizes of its profile.</summary>
internal sealed record SteelSection(string Family, string Name, Profile Profile);

/// <summary>A kind of profile, with the sizes that it uses, or a material.</summary>
internal sealed record ProfileChoice(string Key, string Label, string[] Sizes);

/// <summary>What a style of columns or beams can be made of.</summary>
internal sealed record ProfileChoices(ProfileChoice[] Kinds, ProfileChoice[] Materials);

/// <summary>
/// A column or a beam that changed. It is <c>Scale</c> times larger than its solid says; the other sizes are real ones. The
/// ends are the bottom and top of a column, or those of the line of a beam.
/// </summary>
internal sealed record ChangedMember(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, JsonElement Solid, string Material, double Length,
    double Volume, double[][] Ends, BlockSource? Blocks = null)
{
    /// <summary>The coating around a column, a solid of its own that is the part Coating. Null without one.</summary>
    public JsonElement? Coating { get; init; }

    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }

    /// <summary>How to run its Grasshopper definition, when Rhino makes its shape. The solid is empty then.</summary>
    public Gh.GhRun? Grasshopper { get; init; }
}
