using CurvaLite.Core;

namespace CurvaLite.UI;

/// <summary>
/// The ready shapes of a hole as VisualARQ offers them: circle, quarter arc, pointed arch and round arch. Arcs are drawn
/// with straight sides, 24 to the quarter, as the shape of a hole has no curves yet. The shape is one unit wide and high,
/// and a style stretches it to the size of its openings.
/// </summary>
internal static class ReadyShapes
{
    private const int Steps = 24;

    /// <summary>The choices of the row Shape, by key. Own shapes come from a curve and have no key.</summary>
    public static ProfileChoice[] Choices { get; } =
    [
        new("rectangle", "Rectangle", []), new("circle", "Circle", []), new("quarter_arc", "Quarter arc", []),
        new("pointed_arch", "Pointed arch", []), new("round_arch", "Round arch", []), new("own", "Own shape", []),
    ];

    /// <summary>The corners across and up of a ready shape. Null for the rectangle, which needs none.</summary>
    public static double[][]? Of(string key) => key switch
    {
        "circle" => [.. Enumerable.Range(0, Steps * 4).Select(i => Arc(0, 0.5, 0.5, 360.0 * i / (Steps * 4)))],
        "quarter_arc" => [[-0.5, 0], .. Enumerable.Range(0, Steps + 1).Select(i => Arc(-0.5, 0, 1, 90.0 * i / Steps))],
        "round_arch" => [[-0.5, 0], [0.5, 0], .. Enumerable.Range(0, (Steps * 2) + 1).Select(i => Arc(0, 0.5, 0.5, 180.0 * i / (Steps * 2)))],
        "pointed_arch" => Pointed(),
        _ => null,
    };

    /// <summary>The key of the ready shape that these corners are, or "own" when they are another one.</summary>
    public static string KeyOf(double[][]? shape)
    {
        if (shape is null)
        {
            return "rectangle";
        }
        return Choices.Select(c => c.Key).FirstOrDefault(k => Of(k) is { } ready && Same(ready, shape)) ?? "own";
    }

    /// <summary>A corner on an arc. Rounded, so that a corner that should be 0 is not -1e-17: the shape would be saved as another one.</summary>
    private static double[] Arc(double x, double y, double radius, double degrees) =>
        [Clean(x + (radius * Math.Cos(degrees * Math.PI / 180))), Clean(y + (radius * Math.Sin(degrees * Math.PI / 180)))];

    private static double Clean(double value) => Math.Round(value, 9) + 0.0;

    /// <summary>Two arcs of a radius as large as the width, meeting at the top: the spring is as high as the arch is.</summary>
    private static double[][] Pointed()
    {
        double spring = 1 - Math.Sqrt(0.75);
        return
        [
            [-0.5, 0], [0.5, 0],
            .. Enumerable.Range(0, Steps + 1).Select(i => Arc(-0.5, spring, 1, 60.0 * i / Steps)),
            .. Enumerable.Range(1, Steps).Select(i => Arc(0.5, spring, 1, 120 + (60.0 * i / Steps))),
        ];
    }

    /// <summary>Whether a shape is a ready one, stretched or not. Corners are taken in the order that they were given.</summary>
    private static bool Same(double[][] ready, double[][] shape)
    {
        if (ready.Length != shape.Length)
        {
            return false;
        }
        double[] low = [shape.Min(p => p[0]), shape.Min(p => p[1])], high = [shape.Max(p => p[0]), shape.Max(p => p[1])];
        double[] size = [Math.Max(high[0] - low[0], 1e-9), Math.Max(high[1] - low[1], 1e-9)];
        return ready.All(r => shape.Any(p => Math.Abs(((p[0] - low[0]) / size[0]) - (r[0] + 0.5)) < 1e-6 && Math.Abs(((p[1] - low[1]) / size[1]) - r[1]) < 1e-6));
    }
}
