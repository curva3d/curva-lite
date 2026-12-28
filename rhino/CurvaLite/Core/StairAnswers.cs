using System.Text.Json;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A stair style: the slab under the steps, what a plan shows, and whether the comfort rule is on.</summary>
internal sealed record StairStyle(
    string Name, double SlabThickness, bool ShowsArrow, bool ShowsNumbers, bool ComfortRule, double ComfortLowest = 0.54, double ComfortHighest = 0.70) : IStyle
{
    /// <summary>Treads and risers as boards without a slab under them, or null for one slab.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StairBoards? Boards { get; init; }

    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    /// <summary>The material of each part of the stair by its name (Treads, Risers, Flights, Corner steps, Landings), or null for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? PartMaterials { get; init; }

    /// <summary>Curved landing edges: at a corner of under 120° the landing's edges are arcs. Off, the landings are square.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CurvedLandings { get; init; }

    /// <summary>Balanced turns: the steps before and after a corner share its turn. The core reads it; no window sets it yet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Balanced { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The boards of a stair. A riser thickness of 0 leaves the steps open.</summary>
internal sealed record StairBoards(double TreadThickness, double Nosing, double RiserThickness)
{
    /// <summary>What a style starts with when its boards are switched on.</summary>
    public static readonly StairBoards Starting = new(0.025, 0.05, 0.025);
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

internal sealed record StairFacts(double Height, int Steps, double Riser, string? Note, bool IsFull)
{
    /// <summary>The turning angle of a spiral stair, in degrees.</summary>
    public double? Angle { get; init; }

    /// <summary>Where the stair ends in plan (metres), when its steps run out before the last click; otherwise null.</summary>
    public double[]? EndsAt { get; init; }
}

/// <summary>
/// A stair that changed. It is <c>Scale</c> times larger than its solid says; the other sizes are real ones. The points are
/// where it starts, where it turns and where it ends.
/// </summary>
internal sealed record ChangedStair(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, JsonElement Solid, int Steps, double Riser, double Volume,
    string? Note, double[][] Points)
{
    /// <summary>The turning angle of a spiral stair, in degrees.</summary>
    public double? Angle { get; init; }

    /// <summary>Whether its style gives a part a material, so that its parts are drawn apart. Otherwise it is one solid.</summary>
    public bool Split { get; init; }

    /// <summary>The parts that the solid is joined from, by name, with the material that the style gives them.</summary>
    public StairPartSolid[] Parts { get; init; } = [];
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>One part of a stair: its name as OPO gives it, its solid, and the material its style gives it, or null.</summary>
internal sealed record StairPartSolid(string Name, JsonElement Solid, string? Material);

/// <summary>A text in a plan, level and centred on its place in the model.</summary>
internal sealed record PlanText(string Text, double[] At, double Height);
