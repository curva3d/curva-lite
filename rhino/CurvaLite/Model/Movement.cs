using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Puts what Rhino did to a block into the core's words: move, rotate, mirror and scale. It only
/// translates; the core decides what happens to the wall or door.
/// </summary>
internal static class Movement
{
    private const double Tiny = 1e-9;

    /// <summary>
    /// The core's transforms that together do this, or null when walls and doors would not stay upright.
    /// <paramref name="along"/> is the direction to scale along when it makes no difference.
    /// </summary>
    public static List<JsonObject>? Describe(Transform move, Units units, Vector3d along)
    {
        if (!IsUpright(move))
        {
            return null;
        }
        (double a, double b, double c, double d) = (move.M00, move.M01, move.M10, move.M11);
        double determinant = (a * d) - (b * c);
        if (!(Math.Abs(determinant) > Tiny))
        {
            return null;
        }
        List<JsonObject> steps = [];
        double height = move.M22;
        double[] shift = [move.M03 / units.Scale, move.M13 / units.Scale, move.M23 / units.Scale];
        bool rigid = Math.Abs((a * a) + (c * c) - 1) < 1e-8 && Math.Abs((b * b) + (d * d) - 1) < 1e-8
            && Math.Abs((a * b) + (c * d)) < 1e-8;
        List<(double[] Direction, double Factor)> scales = [];
        if (!rigid)
        {
            (a, b, c, d) = Scales(scales, a, b, c, d, along);
        }
        scales.Add(([0, 0, 1], height));
        bool onlyScales = Math.Abs(a - 1) < Tiny && Math.Abs(d - 1) < Tiny;
        foreach ((double[] direction, double factor) in scales.Where(s => Math.Abs(s.Factor - 1) > Tiny))
        {
            steps.Add(Scale(direction, factor, onlyScales ? shift : null));
        }
        if (determinant < 0)
        {
            AddMirror(steps, a, c, shift);
        }
        else
        {
            AddTurn(steps, a, c, shift);
        }
        double[] rest = [.. shift.Select(Round)];
        if (rest.Any(v => v != 0))
        {
            steps.Add(new JsonObject { ["kind"] = "move", ["by"] = Edits.Numbers(rest) });
        }
        return steps;
    }

    private static bool IsUpright(Transform m) =>
        m.M22 > Tiny && new[] { m.M02, m.M12, m.M20, m.M21 }.All(v => Math.Abs(v) < 1e-8);

    /// <summary>Without the rounding left over from multiplying matrices: a millionth of a millimetre.</summary>
    private static double Round(double v) => Math.Round(v, 9) + 0.0;

    /// <summary>
    /// Adds the scales in plan and gives back what is left: a turn or a mirror. The scales are done first.
    /// </summary>
    private static (double A, double B, double C, double D) Scales(
        List<(double[] Direction, double Factor)> scales, double a, double b, double c, double d, Vector3d along)
    {
        // The squares of the scales are the eigenvalues of the matrix times itself turned over.
        (double p, double q, double r) = ((a * a) + (c * c), (a * b) + (c * d), (b * b) + (d * d));
        double middle = (p + r) / 2;
        double apart = Math.Sqrt(((p - r) * (p - r) / 4) + (q * q));
        (double first, double second) = (Math.Sqrt(middle + apart), Math.Sqrt(middle - apart));
        (double x, double y) = (along.X, along.Y);
        if (apart > 1e-9 * middle)
        {
            (x, y) = Math.Abs(q) > 1e-12 * middle ? (q, middle + apart - p) : p >= r ? (1.0, 0.0) : (0.0, 1.0);
        }
        double size = Math.Sqrt((x * x) + (y * y));
        (x, y) = size > 0 ? (x / size, y / size) : (1.0, 0.0);
        scales.Add(([x, y, 0], first));
        scales.Add(([-y, x, 0], second));
        // Undo the scales: multiply by the inverse of the stretch along x, y and across it.
        (double u, double v) = (1 / first, 1 / second);
        (double s00, double s01, double s11) = ((u * x * x) + (v * y * y), (u - v) * x * y, (u * y * y) + (v * x * x));
        return ((a * s00) + (b * s01), (a * s01) + (b * s11), (c * s00) + (d * s01), (c * s01) + (d * s11));
    }

    /// <summary>
    /// One scale. With a <paramref name="shift"/>, its centre is the place that Rhino kept still, so that a
    /// door is never somewhere else in between. What that moves is taken out of the shift.
    /// </summary>
    private static JsonObject Scale(double[] direction, double factor, double[]? shift)
    {
        double[] centre = [0, 0, 0];
        if (shift is not null)
        {
            double moved = direction.Zip(shift, (d, s) => d * s).Sum();
            for (int i = 0; i < 3; i++)
            {
                centre[i] = direction[i] * moved / (1 - factor);
                shift[i] -= direction[i] * moved;
            }
        }
        return new JsonObject
        {
            ["kind"] = "scale",
            ["centre"] = Edits.Numbers(centre),
            ["direction"] = Edits.Numbers(direction),
            ["factor"] = factor,
        };
    }
    /// <summary>
    /// A turn about its own centre, so that a door is never somewhere else in between. What the turn moves
    /// is taken out of the shift.
    /// </summary>
    private static void AddTurn(List<JsonObject> steps, double cos, double sin, double[] shift)
    {
        double angle = Math.Atan2(sin, cos) * 180 / Math.PI;
        if (Math.Abs(angle) < 1e-7)
        {
            return;
        }
        double whole = Math.Round(angle, 6);
        angle = Math.Abs(angle - whole) < Tiny ? whole : angle;
        double half = 0.5 / Math.Tan(angle * Math.PI / 360);
        double[] centre = [(shift[0] / 2) - (shift[1] * half), (shift[1] / 2) + (shift[0] * half)];
        steps.Add(new JsonObject { ["kind"] = "rotate", ["centre"] = Edits.Numbers(centre), ["angle"] = angle });
        (shift[0], shift[1]) = (0, 0);
    }

    private static void AddMirror(List<JsonObject> steps, double cos, double sin, double[] shift)
    {
        double angle = Math.Atan2(sin, cos) / 2;
        (double x, double y) = (Math.Cos(angle), Math.Sin(angle));
        double glide = (shift[0] * x) + (shift[1] * y);
        double[] point = [(shift[0] - (glide * x)) / 2, (shift[1] - (glide * y)) / 2];
        steps.Add(new JsonObject
        {
            ["kind"] = "mirror",
            ["point"] = Edits.Numbers(point),
            ["direction"] = Edits.Numbers(x, y),
        });
        (shift[0], shift[1]) = (glide * x, glide * y);
    }
}