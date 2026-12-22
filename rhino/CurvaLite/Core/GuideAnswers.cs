using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>Which kinds of objects move with the guides of a style.</summary>
internal sealed record GuideHolds(bool Walls, bool CurtainWalls, bool Columns, bool Beams, bool Slabs, bool Stairs, bool Railings, bool Others,
    bool Furniture = true, bool Elements = true, bool Annotations = true, bool Spaces = true, bool Roofs = true);

/// <summary>A guide style.</summary>
/// <param name="Name">Its name.</param>
/// <param name="TextDirection">Which way the labels run: <c>horizontal</c>, <c>vertical</c> or <c>along</c>.</param>
/// <param name="TextPlace">Where the labels are: <c>both</c>, <c>start</c> or <c>end</c>.</param>
/// <param name="Label">What is around a label: <c>none</c>, <c>rounded</c>, <c>rectangle</c> or <c>hexagon</c>.</param>
/// <param name="TextHeight">The height of the letters.</param>
/// <param name="Holds">Which kinds of objects move with its guides.</param>
/// <param name="Shows">Where its guides show: <c>nowhere</c>, <c>every_level</c> or <c>current_plane</c>.</param>
/// <param name="InFront">Whether its guides are drawn over the objects in front of them.</param>
/// <param name="SnapRadius">How near to a guide an object has to be to lie on it, in metres.</param>
/// <param name="Font">The font of its labels, or null for Arial.</param>
internal sealed record GuideStyle(
    string Name, string TextDirection, string TextPlace, string Label, double TextHeight, GuideHolds Holds, string Shows, bool InFront, double SnapRadius = 0.001, string? Font = null, string? AnnotationStyle = null) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The guide styles of a file, as they are saved in it.</summary>
internal sealed record GuideStyleList(int Version, GuideStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>A label of a guide: where its middle is and which way its text runs, and what to draw in that frame.</summary>
internal sealed record GuideLabel(Frame Frame, DrawnTag Drawn);

/// <summary>The points a user drags on a guide, in metres.</summary>
internal sealed record GuideHandles(double[] Start, double[] End, double[] Top, double[] Bottom, bool Curved = false);

/// <summary>A guide that changed. Its line and labels are in its frame.</summary>
internal sealed record ChangedGuide(
    JsonElement Record, Frame Frame, bool ShapeChanged, double[][][] Lines, GuideLabel[] Labels, GuideHandles Handles, string Shows, bool InFront)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>A guide in a drawing or seen from aside: its lines, and labels whose frames are in the model.</summary>
internal sealed record DrawnGuide(Guid Id, double[][][] Lines, GuideLabel[] Labels, bool InFront);

/// <summary>A plain Rhino object for the core: the corners of its edges, in metres.</summary>
internal sealed record PlainObject(Guid Id, double[][] Points);

/// <summary>The edits of guides. Distances are in metres.</summary>
internal static class GuideEdits
{
    /// <summary>Draw a guide. Without a name it gets the next free label.</summary>
    public static JsonObject Add(Guid id, double[] start, double[] end, LevelList levels, JsonObject settings) => Edits.Make(
        "add_guide", id, ("start", Edits.Flat(start)), ("end", Edits.Flat(end)), ("levels", Edits.Json(levels)), ("settings", settings.DeepClone()));

    /// <summary>Draw a guide along a curve, whose points come with the start and the end as its first and last.</summary>
    public static JsonObject Add(Guid id, IReadOnlyList<double[]> path, LevelList levels, JsonObject settings) => Edits.Make(
        "add_guide", id, ("start", Edits.Flat(path[0])), ("end", Edits.Flat(path[^1])), ("path", Edits.Flats(path)), ("levels", Edits.Json(levels)),
        ("settings", settings.DeepClone()));

    /// <summary>Draw a grid of guides between two corners: first the columns, then the rows.</summary>
    public static JsonObject Grid(
        IEnumerable<Guid> ids, double[] from, double[] to, int rows, int columns, string firstRow, string firstColumn, LevelList levels,
        JsonObject settings) => new()
        {
            ["do"] = "add_guide_grid",
            ["ids"] = Edits.Ids(ids),
            ["from"] = Edits.Flat(from),
            ["to"] = Edits.Flat(to),
            ["rows"] = rows,
            ["columns"] = columns,
            ["first_row"] = firstRow,
            ["first_column"] = firstColumn,
            ["levels"] = Edits.Json(levels),
            ["settings"] = settings.DeepClone(),
        };

    /// <summary>Move the start or the end of a guide. What lies on it stays.</summary>
    public static JsonObject MoveEnd(Guid id, string end, double[] to) => Edits.Make("move_guide_end", id, ("end", end), ("to", Edits.Flat(to)));

    /// <summary>Move the top of a guide to a height.</summary>
    public static JsonObject MoveTop(Guid id, double z) => Edits.Make("move_guide_top", id, ("z", z));

    /// <summary>Move the bottom of a guide to a height.</summary>
    public static JsonObject MoveBottom(Guid id, double z) => Edits.Make("move_guide_bottom", id, ("z", z));

    /// <summary>Transform objects, and with the guides among them what lies on those.</summary>
    /// <param name="ids">The objects.</param>
    /// <param name="by">How.</param>
    /// <param name="free">Objects that were let go from their guides.</param>
    public static JsonObject MoveWith(IEnumerable<Guid> ids, JsonObject by, IEnumerable<Guid> free) =>
        new() { ["do"] = "move_with_guides", ["ids"] = Edits.Ids(ids), ["by"] = by.DeepClone(), ["free"] = Edits.Ids(free) };
}
