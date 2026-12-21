using Eto.Drawing;
using Eto.Forms;
using Rhino.Geometry;

namespace CurvaLite.UI;

/// <summary>A picture of lines: from above on the left, and in 3D on the right.</summary>
internal sealed class ExamplePicture : Drawable
{
    private const int Border = 10;

    private (Line[] Lines, bool IsDetail)[] shown = [];
    private string message = "";

    public ExamplePicture()
    {
        Height = 130;
        Paint += (_, e) => Draw(e.Graphics, new RectangleF(0, 0, Width, Height));
    }

    /// <summary>How often it was filled, for tests.</summary>
    internal int Times { get; private set; }

    /// <summary>What is shown, for tests.</summary>
    internal IReadOnlyList<(Line[] Lines, bool IsDetail)> Drawn => shown;

    /// <summary>What it says instead of a picture, for tests.</summary>
    internal string Message => message;

    public void Show((Line[] Lines, bool IsDetail)[] lines, string text = "")
    {
        (shown, message) = (lines, text);
        Times++;
        Invalidate();
    }

    private void Draw(Graphics graphics, RectangleF box)
    {
        // Eto's own colour for text stays black when Rhino is dark.
        Color text = Rhino.Runtime.HostUtils.RunningInDarkMode ? Colors.White : Colors.Black;
        if (message.Length > 0)
        {
            graphics.DrawText(SystemFonts.Default(), new SolidBrush(text), RectangleF.Inflate(box, new SizeF(-Border, -Border)), message);
            return;
        }
        // The picture has a ground of its own. Without one it is white lines on the white of a window that does not follow Rhino.
        bool dark = Rhino.Runtime.HostUtils.RunningInDarkMode;
        graphics.FillRectangle(dark ? new Color(0.17f, 0.17f, 0.18f) : Colors.White, box);
        graphics.DrawRectangle(dark ? new Color(0.4f, 0.4f, 0.4f) : new Color(0.7f, 0.7f, 0.7f), new RectangleF(box.X, box.Y, box.Width - 1, box.Height - 1));
        float half = box.Width / 2;
        DrawLines(graphics, new RectangleF(box.X, box.Y, half, box.Height), p => new Point2d(p.X, -p.Y), text);
        // From the front, the right and above, with upright lines upright.
        DrawLines(graphics, new RectangleF(box.X + half, box.Y, half, box.Height),
            p => new Point2d((p.X * 0.87) + (p.Y * 0.5), (p.X * 0.25) - (p.Y * 0.43) - (p.Z * 0.87)), text);
    }

    /// <summary>Draw the lines as large as they fit.</summary>
    private void DrawLines(Graphics graphics, RectangleF box, Func<Point3d, Point2d> onPaper, Color color)
    {
        (Point2d A, Point2d B, bool IsDetail)[] lines =
            [.. shown.SelectMany(s => s.Lines.Select(l => (onPaper(l.From), onPaper(l.To), s.IsDetail)))];
        if (lines.Length == 0)
        {
            return;
        }
        Point2d[] points = [.. lines.SelectMany(l => new[] { l.A, l.B })];
        (double left, double right) = (points.Min(p => p.X), points.Max(p => p.X));
        (double top, double bottom) = (points.Min(p => p.Y), points.Max(p => p.Y));
        double scale = Math.Min((box.Width - (2 * Border)) / Math.Max(right - left, 1e-9), (box.Height - (2 * Border)) / Math.Max(bottom - top, 1e-9));
        PointF On(Point2d p) => new(
            (float)(box.Center.X + ((p.X - ((left + right) / 2)) * scale)), (float)(box.Center.Y + ((p.Y - ((top + bottom) / 2)) * scale)));
        using Pen line = new(color, 1);
        using Pen thin = new(new Color(color, 0.4f), 1);
        foreach ((Point2d a, Point2d b, bool isDetail) in lines)
        {
            graphics.DrawLine(isDetail ? thin : line, On(a), On(b));
        }
    }
}
