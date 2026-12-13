using System.Drawing;
using System.Drawing.Drawing2D;

namespace CurvaLite.UI;

/// <summary>Curva Lite's own icons, drawn when they are needed so that they are sharp at any size.</summary>
internal static class Icons
{
    public static Icon Make(ObjectKind kind, Size size)
    {
        using Bitmap picture = new(Math.Max(size.Width, 16), Math.Max(size.Height, 16));
        using (Graphics g = Graphics.FromImage(picture))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(picture.Width / 16f, picture.Height / 16f);
            using Pen pen = new(Color.FromArgb(70, 90, 110), 1.2f);
            using Brush fill = new SolidBrush(Color.FromArgb(175, 195, 210));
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
            else
            {
                // A door in plan: the leaf and its swing.
                g.FillRectangle(fill, 2, 3, 2, 11);
                g.DrawRectangle(pen, 2, 3, 2, 11);
                g.DrawArc(pen, -7, 3, 21, 22, 270, 90);
            }
        }
        return Icon.FromHandle(picture.GetHicon());
    }
}