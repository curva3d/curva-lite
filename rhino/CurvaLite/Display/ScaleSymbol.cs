using System.Drawing;
using CurvaLite.UI;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Draws a bar with a round length in the lower right corner of every parallel view, with its length in the units of the file.
/// The length follows the zoom. A perspective view has no scale, so it gets no bar. The bar is drawn on top of the view and is
/// left out of prints.
/// </summary>
internal sealed class ScaleSymbol : DisplayConduit
{
    /// <summary>The longest the bar may be on screen, in pixels.</summary>
    private const double TargetPixels = 120;

    /// <summary>How far the bar stands from the lower right corner of the view, in pixels.</summary>
    private const int Margin = 30, Tick = 6, TextHeight = 13;

    /// <summary>The least distance from the edge of the view that a text keeps, in pixels.</summary>
    private const double Edge = 4;

    private const string Font = "Arial";

    /// <summary>Whether the bar is drawn in a view: the switch is on, the view is not printed, and the view is parallel.</summary>
    public static bool Draws(bool isOn, bool isPrinting, RhinoViewport view) => isOn && !isPrinting && view.IsParallelProjection;

    /// <summary>
    /// Where the centre of a text goes, so that the whole text stays inside the view, also when it is wider than the bar.
    /// </summary>
    public static double TextCentre(double centre, double textWidth, double viewWidth)
    {
        double half = textWidth / 2;
        double low = Edge + half, high = Math.Max(low, viewWidth - Edge - half);
        return Math.Clamp(centre, low, high);
    }

    /// <inheritdoc/>
    protected override void DrawForeground(DrawEventArgs e)
    {
        if (e.RhinoDoc is not { } doc || !Draws(ViewSwitches.ScaleSymbol, e.Display.IsPrinting, e.Viewport))
        {
            return;
        }
        RhinoViewport view = e.Viewport;
        // In a parallel view one model unit has the same length on screen wherever it is.
        double perUnit = view.WorldToClient(Point3d.Origin).DistanceTo(view.WorldToClient(Point3d.Origin + view.CameraX));
        double length = ScaleLength.Round(perUnit, TargetPixels);
        if (length <= 0)
        {
            return;
        }
        double pixels = length * perUnit;
        double right = view.Size.Width - Margin, y = view.Size.Height - Margin;
        double left = right - pixels;
        Color color = Color.FromArgb(70, 70, 70);
        e.Display.Draw2dLine(new PointF((float)left, (float)y), new PointF((float)right, (float)y), color, 2);
        foreach (double x in new[] { left, right })
        {
            e.Display.Draw2dLine(new PointF((float)x, (float)(y - Tick)), new PointF((float)x, (float)(y + Tick)), color, 2);
        }
        string text = SettingField.ShowExactly(length / Units.Of(doc).Scale, doc);
        double width = e.Display.Measure2dText(text, Point2d.Origin, false, 0, TextHeight, Font).Width;
        double centre = TextCentre((left + right) / 2, width, view.Size.Width);
        e.Display.Draw2dText(text, color, new Point2d(centre, y - Tick - 4), true, TextHeight, Font);
    }
}
