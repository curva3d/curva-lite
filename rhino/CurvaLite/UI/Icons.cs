using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Microsoft's System.Drawing is for Windows only. Rhino for Mac brings its own, which should draw these too:
// https://discourse.mcneel.com/t/system-drawing-common-not-compatible-with-macos-anymore/166565
#pragma warning disable CA1416

namespace CurvaLite.UI;

/// <summary>Curva Lite's own icons, drawn when they are needed so that they are sharp at any size.</summary>
internal static class Icons
{
    public static Icon Make(ObjectKind kind, Size size) => Draw(size, (g, pen, fill) =>
        {
            if (kind == ObjectKind.Wall)
            {
                // Two walls that meet in a corner, in plan.
                Point[] corner = [new(2, 2), new(14, 2), new(14, 6), new(6, 6), new(6, 14), new(2, 14)];
                g.FillPolygon(fill, corner);
                g.DrawPolygon(pen, corner);
            }
            else if (kind == ObjectKind.Opening)
            {
                // A wall with a hole, seen from the front.
                g.FillRectangle(fill, 1, 3, 14, 11);
                g.DrawRectangle(pen, 1, 3, 14, 11);
                g.FillRectangle(Brushes.White, 5, 6, 6, 8);
                g.DrawRectangle(pen, 5, 6, 6, 8);
            }
            else if (kind == ObjectKind.Window)
            {
                // Two leaves in a frame, seen from the front.
                g.FillRectangle(fill, 2, 2, 12, 12);
                g.DrawRectangle(pen, 2, 2, 12, 12);
                g.FillRectangle(Brushes.White, 4, 4, 3, 8);
                g.FillRectangle(Brushes.White, 9, 4, 3, 8);
                g.DrawLine(pen, 8, 2, 8, 14);
            }
            else if (kind == ObjectKind.Slab)
            {
                // A plate with two layers, seen from above and aside.
                Point[] top = [new(1, 7), new(6, 3), new(15, 3), new(10, 7)];
                Point[] front = [new(1, 7), new(10, 7), new(15, 3), new(15, 8), new(10, 12), new(1, 12)];
                g.FillPolygon(Brushes.White, top);
                g.FillPolygon(fill, front);
                g.DrawPolygon(pen, top);
                g.DrawPolygon(pen, front);
                g.DrawLine(pen, 10, 7, 10, 12);
            }
            else if (kind == ObjectKind.Roof)
            {
                // A gable roof seen from the front: two slopes over a plate.
                Point[] slopes = [new(1, 9), new(8, 2), new(15, 9)];
                g.FillPolygon(fill, slopes);
                g.DrawPolygon(pen, slopes);
                g.DrawLine(pen, 3, 9, 3, 13);
                g.DrawLine(pen, 13, 9, 13, 13);
            }
            else if (kind == ObjectKind.Column)
            {
                // Seen from the front, on a base.
                g.FillRectangle(fill, 5, 2, 6, 11);
                g.DrawRectangle(pen, 5, 2, 6, 11);
                g.DrawLine(pen, 1, 13, 15, 13);
            }
            else if (kind == ObjectKind.Beam)
            {
                // On two supports, seen from the front.
                g.FillRectangle(fill, 1, 4, 14, 4);
                g.DrawRectangle(pen, 1, 4, 14, 4);
                g.DrawLine(pen, 3, 8, 3, 14);
                g.DrawLine(pen, 13, 8, 13, 14);
            }
            else if (kind == ObjectKind.Stair)
            {
                // Four steps on their slab, seen from aside.
                Point[] steps = [new(1, 14), new(1, 11), new(4, 11), new(4, 8), new(7, 8), new(7, 5), new(10, 5), new(10, 2), new(14, 2), new(14, 5), new(5, 14)];
                g.FillPolygon(fill, steps);
                g.DrawPolygon(pen, steps);
            }
            else if (kind == ObjectKind.Railing)
            {
                // Two posts with a rail and balusters, seen from the front.
                g.FillRectangle(fill, 1, 2, 14, 2);
                g.DrawRectangle(pen, 1, 2, 14, 2);
                foreach (int x in new[] { 2, 6, 10, 14 })
                {
                    g.DrawLine(pen, x, 4, x, 14);
                }
            }
            else if (kind == ObjectKind.CurtainWall)
            {
                // A frame with six panes, seen from the front.
                g.FillRectangle(Brushes.White, 1, 2, 14, 12);
                g.FillRectangle(fill, 1, 11, 14, 3);
                g.DrawRectangle(pen, 1, 2, 14, 12);
                g.DrawLine(pen, 6, 2, 6, 14);
                g.DrawLine(pen, 10, 2, 10, 14);
                g.DrawLine(pen, 1, 11, 15, 11);
            }
            else if (kind == ObjectKind.Space)
            {
                // A room in plan with its label.
                g.FillRectangle(fill, 2, 2, 12, 12);
                g.DrawRectangle(pen, 2, 2, 12, 12);
                g.DrawLine(pen, 5, 7, 11, 7);
                g.DrawLine(pen, 6, 10, 10, 10);
            }
            else if (kind == ObjectKind.Tag)
            {
                // A label with a line to what it belongs to.
                Point[] frame = [new(1, 5), new(4, 1), new(12, 1), new(15, 5), new(12, 9), new(4, 9)];
                g.FillPolygon(fill, frame);
                g.DrawPolygon(pen, frame);
                g.DrawLine(pen, 5, 5, 11, 5);
                g.DrawLine(pen, 8, 9, 8, 15);
            }
            else if (kind == ObjectKind.Section)
            {
                DrawSection(g, pen, fill);
            }
            else if (kind == ObjectKind.Guide)
            {
                DrawGuide(g, pen, fill);
            }
            else
            {
                // A door in plan: the leaf and its swing.
                g.FillRectangle(fill, 2, 3, 2, 11);
                g.DrawRectangle(pen, 2, 3, 2, 11);
                g.DrawArc(pen, -7, 3, 21, 22, 270, 90);
            }
        });

    /// <summary>A guide in plan: a long line with a round label at its end.</summary>
    private static void DrawGuide(Graphics g, Pen pen, Brush fill)
    {
        using Pen dashed = new(pen.Color, pen.Width) { DashStyle = DashStyle.Dash };
        g.DrawLine(dashed, 1, 15, 10, 6);
        g.FillEllipse(fill, 9, 1, 6, 6);
        g.DrawEllipse(pen, 9, 1, 6, 6);
    }

    /// <summary>The icon of the panel with the levels: three floors of a building, seen from the front.</summary>
    public static Icon Levels(Size size) => Draw(size, (g, pen, fill) =>
    {
        foreach (int top in new[] { 2, 7, 12 })
        {
            g.FillRectangle(fill, 2, top, 12, 2);
            g.DrawRectangle(pen, 2, top, 12, 2);
        }
    });

    /// <summary>The icon of the panel with the sections.</summary>
    public static Icon Sections(Size size) => Draw(size, DrawSection);

    /// <summary>The icon of the panel with the clash tests: two boxes that overlap, and the overlap in red.</summary>
    public static Icon Clashes(Size size) => Draw(size, (g, pen, fill) =>
    {
        g.FillRectangle(fill, 1, 5, 9, 9);
        g.DrawRectangle(pen, 1, 5, 9, 9);
        g.FillRectangle(Brushes.White, 6, 2, 9, 9);
        g.DrawRectangle(pen, 6, 2, 9, 9);
        g.FillRectangle(Brushes.Red, 6, 5, 4, 6);
    });

    /// <summary>The icon of the panel with the tables: a header and rows.</summary>
    public static Icon Tables(Size size) => Draw(size, (g, pen, fill) =>
    {
        g.FillRectangle(fill, 2, 2, 12, 3);
        g.DrawRectangle(pen, 2, 2, 12, 12);
        foreach (int y in new[] { 5, 8, 11 })
        {
            g.DrawLine(pen, 2, y, 14, y);
        }
        g.DrawLine(pen, 7, 2, 7, 14);
    });

    /// <summary>The icon of plan and section drawings: a sheet with a few rooms.</summary>
    public static Icon Drawing(Size size) => Draw(size, (g, pen, _) =>
    {
        g.FillRectangle(Brushes.White, 2, 2, 12, 12);
        g.DrawRectangle(pen, 2, 2, 12, 12);
        g.DrawLines(pen, (Point[])[new(5, 12), new(5, 5), new(11, 5), new(11, 9)]);
        g.DrawLine(pen, 5, 9, 8, 9);
    });

    /// <summary>A section line in plan, with an arrow at both ends.</summary>
    private static void DrawSection(Graphics g, Pen pen, Brush fill)
    {
        g.DrawLine(pen, 3, 12, 13, 12);
        foreach (int x in new[] { 3, 13 })
        {
            Point[] head = [new(x - 2, 7), new(x, 2), new(x + 2, 7)];
            g.DrawLine(pen, x, 12, x, 7);
            g.FillPolygon(fill, head);
            g.DrawPolygon(pen, head);
        }
    }

    private static Icon Draw(Size size, Action<Graphics, Pen, Brush> draw)
    {
        try
        {
            return FromPicture(size, draw);
        }
        catch (Exception) when (!OperatingSystem.IsWindows())
        {
            // Nobody has tried this on a Mac yet. A panel without its icon is better than a plug-in that does not load.
            return null!;
        }
    }

    private static Icon FromPicture(Size size, Action<Graphics, Pen, Brush> draw)
    {
        using Bitmap picture = new(Math.Max(size.Width, 16), Math.Max(size.Height, 16));
        using (Graphics g = Graphics.FromImage(picture))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(picture.Width / 16f, picture.Height / 16f);
            using Pen pen = new(Color.FromArgb(70, 90, 110), 1.2f);
            using Brush fill = new SolidBrush(Color.FromArgb(175, 195, 210));
            draw(g, pen, fill);
        }
        using MemoryStream png = new();
        picture.Save(png, ImageFormat.Png);
        using MemoryStream file = new(IconFile(picture.Size, png.ToArray()));
        return new Icon(file);
    }

    /// <summary>An .ico file with one picture. The usual way, a handle to an icon, is there on Windows only.</summary>
    private static byte[] IconFile(Size size, byte[] png)
    {
        const int Header = 22;
        byte[] file = new byte[Header + png.Length];
        // An icon file (1) with one picture, its width and height (0 means 256), one colour plane and 32 bits for a pixel.
        (file[2], file[4], file[6], file[7], file[10], file[12]) = (1, 1, (byte)size.Width, (byte)size.Height, 1, 32);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), png.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(18), Header);
        png.CopyTo(file, Header);
        return file;
    }
}