using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A tag style. Its text has values in it, such as %&lt;tag&gt;%.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Text">What the tag says.</param>
/// <param name="TextHeight">The height of its letters.</param>
/// <param name="Frame">What is around the text: <c>none</c>, <c>rounded</c>, <c>rectangle</c>, <c>hexagon</c> or <c>block</c>.</param>
/// <param name="Block">The block that frames the text when the frame is a block.</param>
/// <param name="Font">The font of the letters, or null for Arial.</param>
/// <param name="Alignment">How the lines lie against each other: <c>left</c>, <c>centre</c> or <c>right</c>.</param>
internal sealed record TagStyle(
    string Name, string Text, double TextHeight, string Frame, string? Block = null, string? Font = null, string Alignment = "centre", string? AnnotationStyle = null) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The tag styles of a file, as they are saved in it.</summary>
internal sealed record TagStyleList(int Version, TagStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>What is drawn of a tag, in its frame and in real metres.</summary>
/// <param name="Texts">The lines of its text. An empty value leaves an empty line.</param>
/// <param name="Frame">What is around them, as in the style.</param>
/// <param name="Block">The block that frames them when the frame is a block.</param>
/// <param name="Font">The font of the letters, or null for Arial.</param>
/// <param name="Alignment">How the lines lie against each other.</param>
/// <param name="Height">The height of its letters.</param>
internal sealed record DrawnTag(
    SectionText[] Texts, string Frame, double Height, string? Block = null, string? Font = null, string Alignment = "centre", string? AnnotationStyle = null);

/// <summary>A tag that changed.</summary>
/// <param name="Record">What to save.</param>
/// <param name="Frame">Where it lies.</param>
/// <param name="ShapeChanged">Whether it looks different.</param>
/// <param name="Drawn">What to draw.</param>
/// <param name="Base">The height of the base of its object, which says on which level that is.</param>
internal sealed record ChangedTag(JsonElement Record, Frame Frame, bool ShapeChanged, DrawnTag Drawn, double Base)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>A tag in a plan drawing.</summary>
internal sealed record PlacedTag(Guid Id, Frame Frame, DrawnTag Drawn);

/// <summary>The edits of tags. Distances are in metres.</summary>
internal static class TagEdits
{
    /// <summary>Give an object a tag.</summary>
    /// <param name="id">The id of the tag.</param>
    /// <param name="element">The object.</param>
    /// <param name="at">Where it goes in plan, or null for beside the object.</param>
    /// <param name="levels">The levels of the file: it lies on the floor of the one that the object is on.</param>
    /// <param name="settings">Its settings.</param>
    public static JsonObject Add(Guid id, Guid element, double[]? at, LevelList levels, JsonObject settings) => Edits.Make(
        "add_tag", id, ("element", element.ToString()), ("at", at is null ? null : Edits.Flat(at)), ("levels", Edits.Json(levels)),
        ("settings", settings.DeepClone()));

    /// <summary>Put a tag at a place, whatever its object does.</summary>
    public static JsonObject Move(Guid id, double[] to) => Edits.Change(ObjectKind.Tag, [id], "position", Edits.Numbers(to));
}
