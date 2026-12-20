using Eto.Drawing;

namespace CurvaLite.UI;

/// <summary>What the button of a way of making shows.</summary>
internal enum WayIcon
{
    Corners,
    ThreePoints,
    Points,
    Curves,
    ClosedCurves,
    Surfaces,
    Room,
    Objects,
    Place,
}

/// <summary>The icons of the ways of making: what the user gives is dark, what is made of it is light.</summary>
internal static class WayIcons
{
    /// <summary>They are drawn four times as large as they show, so that they are sharp on any screen.</summary>
    private const int Size = 20, Sharp = 4;

    private static readonly Color Line = Color.FromArgb(70, 90, 110), Light = Color.FromArgb(175, 195, 210), Given = Color.FromArgb(200, 80, 40);

    public static Image Of(WayIcon icon)
    {
        Bitmap picture = new(Size * Sharp, Size * Sharp, PixelFormat.Format32bppRgba);
        using (Graphics g = new(picture))
        {
            g.AntiAlias = true;
            g.ScaleTransform(Sharp);
            Draw(g, icon);
        }
        return new Icon(Sharp, picture);
    }

    private static void Draw(Graphics g, WayIcon icon)
    {
        switch (icon)
        {
            case WayIcon.Corners:
                Area(g, Line, new(3, 5), new(17, 5), new(17, 15), new(3, 15));
                Dots(g, new(3, 15), new(17, 5));
                break;
            case WayIcon.ThreePoints:
                Area(g, Line, new(2, 12), new(13, 17), new(18, 8), new(7, 3));
                Dots(g, new(2, 12), new(13, 17), new(18, 8));
                break;
            case WayIcon.Points:
                g.DrawLine(new Pen(Light, 4), 3, 15, 17, 5);
                Dots(g, new(3, 15), new(17, 5));
                break;
            case WayIcon.Curves:
                g.DrawLines(new Pen(Light, 5), new PointF(3, 16), new PointF(8, 6), new PointF(17, 4));
                g.DrawLines(new Pen(Given, 1.4f), new PointF(3, 16), new PointF(8, 6), new PointF(17, 4));
                break;
            case WayIcon.ClosedCurves:
                Area(g, Given, new(3, 8), new(9, 3), new(17, 7), new(15, 16), new(5, 16));
                break;
            case WayIcon.Surfaces:
                Area(g, Line, new(1, 14), new(7, 6), new(19, 6), new(13, 14));
                g.DrawLine(Line, 4, 10, 16, 10);
                g.DrawLine(Line, 7, 14, 13, 6);
                break;
            case WayIcon.Room:
                Area(g, Light, new(4, 4), new(16, 4), new(16, 16), new(4, 16));
                g.DrawRectangle(new Pen(Line, 2), 3, 3, 14, 14);
                Dots(g, new PointF(10, 10));
                break;
            case WayIcon.Objects:
                Area(g, Line, new(3, 11), new(11, 11), new(11, 17), new(3, 17));
                Label(g);
                break;
            case WayIcon.Place:
                Label(g);
                Dots(g, new PointF(5, 15));
                break;
        }
    }

    /// <summary>A tag with its line.</summary>
    private static void Label(Graphics g)
    {
        g.DrawLine(Line, 5, 15, 10, 7);
        g.FillRectangle(Colors.White, 9, 2, 9, 6);
        g.DrawRectangle(Line, 9, 2, 9, 6);
    }

    private static void Area(Graphics g, Color edge, params PointF[] corners)
    {
        g.FillPolygon(Light, corners);
        g.DrawPolygon(new Pen(edge, 1.4f), corners);
    }

    private static void Dots(Graphics g, params PointF[] at)
    {
        foreach (PointF point in at)
        {
            g.FillEllipse(Given, point.X - 2, point.Y - 2, 4, 4);
        }
    }
}
