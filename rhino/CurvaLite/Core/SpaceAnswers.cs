using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>How numbers in labels are written.</summary>
/// <param name="Decimals">The most decimals of a number.</param>
/// <param name="Unit">How many of the file's units are in a metre.</param>
internal sealed record NumberFormat(int Decimals, double Unit);

/// <summary>How a floor is filled.</summary>
/// <param name="Pattern">The name of a hatch pattern in Rhino, or empty for no hatch.</param>
/// <param name="Scale">How many times larger the pattern is than it is by itself.</param>
/// <param name="Rotation">How far it is turned, in degrees.</param>
/// <param name="Colour">Its colour as #rrggbb, or null for that of the object.</param>
internal sealed record SpaceHatch(string Pattern, double Scale, double Rotation, string? Colour);

/// <summary>A space style. The text of the label has values in it, such as %&lt;area&gt;%.</summary>
internal sealed record SpaceStyle(
    string Name, SpaceHatch Hatch, bool OutlineInPlan, bool OutlineElsewhere, string Text, double TextHeight, bool Border,
    bool HatchBelowLabel, string? AnnotationStyle = null) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The space styles of a file, as they are saved in it.</summary>
internal sealed record SpaceStyleList(int Version, SpaceStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>
/// What is drawn of a space, in its frame and in real metres. The rings are its outline and then its holes. There are none
/// when nothing closes off the room.
/// </summary>
internal sealed record DrawnSpace(
    double[][][] Rings, SpaceHatch Hatch, bool OutlineInPlan, bool OutlineElsewhere, SectionText[] Texts, bool Border,
    bool HatchBelowLabel, string? AnnotationStyle = null);

/// <summary>
/// The points a user drags, in metres. A space from a curve or a surface has the corners of its outline instead of the point
/// in the room.
/// </summary>
internal sealed record SpaceHandles(double[]? Point, double[] Label, double[][][] Corners);

/// <summary>A space that changed.</summary>
internal sealed record ChangedSpace(
    JsonElement Record, Frame Frame, bool ShapeChanged, DrawnSpace Drawn, double Area, double Perimeter, double Volume,
    SpaceHandles Handles)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>A space in a plan drawing.</summary>
internal sealed record PlacedSpace(Guid Id, Frame Frame, DrawnSpace Drawn);

/// <summary>
/// Something in the model that closes off rooms, in metres: from which height to which, the edges of what is solid in plan,
/// and lines without a thickness.
/// </summary>
internal sealed record RoomBarrier(double Low, double High, double[][][] Rings, double[][][] Lines);

/// <summary>What the core has to be told about the surroundings of a room.</summary>
/// <param name="Levels">The levels of the file, to know how far up a floor goes.</param>
/// <param name="Barriers">What closes off rooms besides walls, curtain walls and columns.</param>
internal sealed record Surroundings(LevelList? Levels, RoomBarrier[] Barriers);

/// <summary>The edits of spaces. Distances are in metres.</summary>
internal static class SpaceEdits
{
    /// <summary>What a space fills: the room around a point.</summary>
    public static JsonObject Room(double[] at) => new() { ["kind"] = "room", ["at"] = Edits.Flat(at) };

    /// <summary>The same: an outline that the user gives.</summary>
    public static JsonObject Outline(JsonObject area) => new() { ["kind"] = "outline", ["area"] = area.DeepClone() };

    /// <summary>Make a space.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="place">What it fills.</param>
    /// <param name="z">The height at which it is drawn. The elevation of the settings is measured from there.</param>
    /// <param name="around">Its surroundings.</param>
    /// <param name="settings">Its settings. Without a height it goes up to the next level.</param>
    public static JsonObject Add(Guid id, JsonObject place, double z, Surroundings around, JsonObject settings) => Edits.Make(
        "add_space", id, ("place", place.DeepClone()), ("z", z), ("around", Edits.Json(around)), ("settings", settings.DeepClone()));

    /// <summary>Let spaces go up to the next level again, whatever height the user gave them.</summary>
    public static JsonObject AutomaticHeight(IEnumerable<Guid> ids, LevelList levels)
    {
        JsonObject edit = Edits.Change(ObjectKind.Space, ids, "height", null);
        edit["around"] = Edits.Json(new Surroundings(levels, []));
        return edit;
    }

    /// <summary>Let a space fill the room around another point.</summary>
    public static JsonObject MovePoint(Guid id, double[] to, Surroundings around) =>
        Edits.Make("move_space_point", id, ("to", Edits.Flat(to)), ("around", Edits.Json(around)));

    public static JsonObject MoveLabel(Guid id, double[] to) => Edits.Make("move_space_label", id, ("to", Edits.Flat(to)));

    /// <param name="id">The space.</param>
    /// <param name="ring">0 for its boundary, and from 1 for its holes.</param>
    /// <param name="corner">Which corner of it, from 0.</param>
    /// <param name="to">Where to.</param>
    public static JsonObject MoveCorner(Guid id, int ring, int corner, double[] to) =>
        Edits.Make("move_space_corner", id, ("ring", ring), ("corner", corner), ("to", Edits.Flat(to)));

    /// <summary>Give a space another room or outline.</summary>
    public static JsonObject SetOutline(Guid id, JsonObject place, Surroundings around) =>
        Edits.Make("set_space_outline", id, ("place", place.DeepClone()), ("around", Edits.Json(around)));

    /// <summary>Fill the rooms of these spaces again.</summary>
    public static JsonObject Update(IEnumerable<Guid> ids, Surroundings around) =>
        new() { ["do"] = "update_spaces", ["ids"] = Edits.Ids(ids), ["around"] = Edits.Json(around) };
}
