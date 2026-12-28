using CurvaLite.Core;

namespace CurvaLite.UI;

/// <summary>
/// The choices of how a curtain wall style counts its cells, across and up. Typing a number makes a fixed number
/// of cells and typing a width makes cells of that width, as typing supports does; a choice of the module or the
/// storeys takes the grid away from that direction.
/// </summary>
internal static class CurtainWallGridChoices
{
    /// <summary>The start of the cells, as the core names them.</summary>
    public static readonly ProfileChoice[] Starts =
    [
        new("start", "Start of the run, or the bottom", []), new("centre", "Middle", []), new("end", "End of the run, or the top", []),
    ];

    /// <summary>How the cells are counted across: by the module of the style, a fixed number or a fixed width.</summary>
    public static readonly ProfileChoice[] Across =
    [
        new("module", "Module", []), new("count", "Fixed number", []), new("size", "Fixed width", []),
    ];

    /// <summary>How the cells are counted up: by the storeys of the style, a fixed number or a fixed height.</summary>
    public static readonly ProfileChoice[] Up =
    [
        new("storeys", "Storeys", []), new("count", "Fixed number", []), new("size", "Fixed height", []),
    ];

    public const int DefaultNumber = 3;
    public const double DefaultSize = 1.5;

    /// <summary>The mode of a direction as its choice names it: the division's kind, or the default when there is none.</summary>
    public static string Mode(CurtainWallDivide? divide, string neutral) => divide?.By ?? neutral;

    /// <summary>The division of a direction after the user chooses a mode. A count or a size keeps what it had.</summary>
    public static CurtainWallDivide? Chosen(string key, CurtainWallDivide? current) => key switch
    {
        "count" => new("count", Number: current?.Number ?? DefaultNumber),
        "size" => new("size", Size: current?.Size ?? DefaultSize, From: current?.From ?? "start"),
        _ => null,
    };

    /// <summary>The division after the user types a number: a fixed number of cells.</summary>
    public static CurtainWallDivide Counted(int number) => new("count", Number: number);

    /// <summary>The division after the user types a width: cells of that width, from where they started before.</summary>
    public static CurtainWallDivide Sized(double size, CurtainWallDivide? current) => new("size", Size: size, From: current?.From ?? "start");

    /// <summary>The division after the user chooses where the cells start. Only a size has a start, so nothing else changes.</summary>
    public static CurtainWallDivide? Starting(string from, CurtainWallDivide? current) =>
        current?.By == "size" ? current with { From = from } : current;

    /// <summary>The grid with one of its directions replaced.</summary>
    public static CurtainWallGrid With(CurtainWallGrid? grid, bool across, CurtainWallDivide? divide) =>
        across ? (grid ?? new CurtainWallGrid()) with { Across = divide } : (grid ?? new CurtainWallGrid()) with { Up = divide };

    /// <summary>The grid of a style left with no direction counted differently is no grid at all.</summary>
    public static CurtainWallGrid? Tidy(CurtainWallGrid? grid) => grid is { Across: null, Up: null } ? null : grid;
}
