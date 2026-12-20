using System.Text.Json;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A stair style: the slab under the steps, what a plan shows, and whether the comfort rule is on.</summary>
internal sealed record StairStyle(
    string Name, double SlabThickness, bool ShowsArrow, bool ShowsNumbers, bool ComfortRule, double ComfortLowest = 0.54, double ComfortHighest = 0.70) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The stair styles of a file, as they are saved in it.</summary>
internal sealed record StairStyleList(int Version, StairStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>What follows from the settings of a stair, in metres.</summary>
/// <param name="Height">From its foot to its top.</param>
/// <param name="Steps">The number of its steps.</param>
/// <param name="Riser">The height of one step.</param>
/// <param name="Note">Why its steps are not comfortable, or null.</param>
/// <param name="IsFull">Whether the points that were clicked so far use all of its steps.</param>
/// <summary>The outline of the hole that a stair needs: closed rings in plan, and the height of the top of the stair.</summary>
internal sealed record Clearance(double Z, double[][][] Outlines);

internal sealed record StairFacts(double Height, int Steps, double Riser, string? Note, bool IsFull);

/// <summary>
/// A stair that changed. It is <c>Scale</c> times larger than its solid says; the other sizes are real ones. The points are
/// where it starts, where it turns and where it ends.
/// </summary>
internal sealed record ChangedStair(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, JsonElement Solid, int Steps, double Riser, double Volume,
    string? Note, double[][] Points)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>A text in a plan, level and centred on its place in the model.</summary>
internal sealed record PlanText(string Text, double[] At, double Height);
