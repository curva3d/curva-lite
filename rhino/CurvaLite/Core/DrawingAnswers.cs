using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>A plane that limits what a drawing shows: a point on it, and the direction to what stays.</summary>
internal sealed record DrawingPlane(double[] Point, double[] Keeps);

/// <summary>How a drawing looks at the model. Its height is null when that depends on the model.</summary>
internal sealed record DrawingView(
    double[] Origin, double[] XAxis, double[] YAxis, DrawingPlane Cut, DrawingPlane? Depth, bool HasProjection, double Width, double? Height)
{
    /// <summary>The corners of the area in the model, when it comes from a curve.</summary>
    public double[][]? Outline { get; init; }

    /// <summary>Whether it looks up from the cut, as a reflected ceiling plan.</summary>
    public bool Reflected { get; init; }

    /// How near two lines of the drawing must be to join, in metres, when the drawing has its own.
    public double? Tolerance { get; init; }

    /// The angle in degrees under which two edges count as one, when the drawing has its own.
    public double? AngleTolerance { get; init; }

    /// <summary>The pieces of a section line with jogs, each with its four planes. Without jogs it is empty.</summary>
    public DrawingPlane[][] Pieces { get; init; } = [];
}

/// <summary>Lines of one object, in the model.</summary>
internal sealed record ObjectLines(Guid Id, double[][][] Lines);

/// <summary>
/// What a drawing shows: the objects, those that are cut, lines that are no part of a solid, where walls or beams join, and
/// the lines of the beams and stairs above the cut, the numbers of the steps of stairs, and the spaces and the tags on the level
/// of a plan.
/// </summary>
internal sealed record DrawingContent(
    Guid[] Shown, Guid[] Cut, ObjectLines[] Lines, Joint[] Joints, ObjectLines[] Overhead, PlanText[] Texts, PlacedSpace[] Spaces, PlacedTag[] Tags, bool IsCurrent)
{
    /// <summary>The guides, in the model. Older answers have none.</summary>
    public DrawnGuide[] Guides { get; init; } = [];

    /// <summary>What a plan cuts at a height of its own. Most answers have none.</summary>
    public OwnCut[] OwnCuts { get; init; } = [];
}

/// <summary>A drawing, and how to make it. When it has no view, <c>Lost</c> says why it cannot be made.</summary>
/// <param name="Drawing">What to save.</param>
/// <param name="Shift">How far its zero moved, in the drawing.</param>
/// <param name="View">How it looks at the model.</param>
/// <param name="Lost">Why it cannot be made.</param>
/// <param name="Content">What it shows.</param>
internal sealed record DrawingPlan(JsonElement Drawing, double[] Shift, DrawingView? View, string? Lost, DrawingContent? Content)
{
    /// <summary>What an opening elevation shows. Other drawings have none.</summary>
    public Elevation? Elevation { get; init; }
}

/// <summary>A line of an opening elevation, in the drawing and in metres. Its kind is the name of a <c>PartKind</c>.</summary>
internal sealed record ElevationLine(string Kind, double[][] Points, string? Colour = null, double? Width = null);

/// <summary>What an opening elevation shows: its lines, its sizes written out, and its reference as a tag.</summary>
internal sealed record Elevation(ElevationLine[] Lines, SectionText[] Texts, PlacedTag Reference, bool IsCurrent);

/// <summary>Doors or windows that share an opening elevation, their reference, those that get it as their tag, and where their drawing goes.</summary>
internal sealed record OpeningGroup(Guid[] Openings, string Reference, Guid[] Untagged, double At);

/// <summary>The drawings of a new opening elevation, and the doors and windows that no tag shows yet.</summary>
internal sealed record OpeningGroups(OpeningGroup[] Groups, Guid[] WithoutTag);

/// <summary>An object that can be drawn: its box in metres, and a text that is another one when its shape changes.</summary>
internal sealed record DrawingObject(Guid Id, double[] Low, double[] High, string Shape);

/// <summary>The changes to a drawing. Distances are in metres.</summary>
internal static class DrawingEdits
{
    public static JsonObject NewPlan(Guid level, double[] a, double[] b, IEnumerable<double[]>? outline = null, JsonObject? settings = null)
    {
        JsonObject edit = new()
        {
            ["do"] = "new_plan",
            ["level"] = level.ToString(),
            ["corners"] = new JsonArray(Edits.Numbers(a[0], a[1]), Edits.Numbers(b[0], b[1])),
        };
        if (outline is not null)
        {
            edit["outline"] = Edits.Flats(outline);
        }
        if (settings is { Count: > 0 })
        {
            edit["settings"] = settings.DeepClone();
        }
        return edit;
    }

    public static JsonObject NewOpeningElevation(IEnumerable<Guid> openings) =>
        new() { ["do"] = "new_opening_elevation", ["openings"] = new JsonArray([.. openings.Select(id => JsonValue.Create(id.ToString()))]) };

    public static JsonObject NewSection(Guid section, JsonObject? settings = null)
    {
        JsonObject edit = new() { ["do"] = "new_section", ["section"] = section.ToString() };
        if (settings is { Count: > 0 })
        {
            edit["settings"] = settings.DeepClone();
        }
        return edit;
    }

    public static JsonObject Change(string setting, JsonNode? value) =>
        new() { ["do"] = "change", ["settings"] = new JsonObject { [setting] = value?.DeepClone() } };

    /// <param name="corner">Which one: anticlockwise from the lowest.</param>
    /// <param name="x">Where to, from the first corner.</param>
    /// <param name="y">The same.</param>
    public static JsonObject MoveCorner(int corner, double x, double y) =>
        new() { ["do"] = "move_corner", ["corner"] = corner, ["to"] = Edits.Numbers(x, y) };
}
