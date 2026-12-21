using System.Drawing;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Draws a short mark at the right edge of each elevation view for every level of every building, with its name and height.
/// The current level is drawn heavier. They are drawn on top of the view each time, so zooming and panning move them without
/// a flicker, and they are not objects: nothing can select them, and they are left out of prints.
/// </summary>
internal sealed class LevelMarks : DisplayConduit
{
    private const int Reach = 46, Gap = 8, TextHeight = 13;
    private const string Font = "Arial";

    /// <inheritdoc/>
    protected override void DrawForeground(DrawEventArgs e)
    {
        if (e.RhinoDoc is not { } doc || !LevelMarkRules.Draws(ViewSwitches.LevelMarks, e.Display.IsPrinting, e.Viewport))
        {
            return;
        }
        RhinoViewport view = e.Viewport;
        if (LevelStore.Find(doc) is not { } levels)
        {
            return;
        }
        // The current level of the active view is the highlighted one in all side views, so that levels can be compared.
        RhinoViewport active = doc.Views.ActiveView is { } found && found is not RhinoPageView ? found.ActiveViewport : view;
        Guid? current = LevelViews.Current(doc, active)?.Id;
        double unit = Units.Of(doc).Scale;
        double right = view.Size.Width;
        // The current level is in the orange of the icons. The others are dark enough to read on a grey background.
        Color highlight = Color.FromArgb(0xd9, 0x58, 0x1b), others = Color.FromArgb(50, 50, 50);
        foreach ((_, Level level, LevelPlace place) in LevelNames.All(levels))
        {
            double y = LevelMarkRules.ScreenY(view, place.Z * unit);
            if (y < 0 || y > view.Size.Height)
            {
                continue;
            }
            bool isCurrent = place.Id == current;
            Color color = isCurrent ? highlight : others;
            e.Display.Draw2dLine(new PointF((float)(right - Gap), (float)y), new PointF((float)(right - Reach), (float)y), color, isCurrent ? 3 : 1);
            string text = $"{level.Name}  {SettingField.ShowExactly(place.Z, doc)}";
            double width = e.Display.Measure2dText(text, Point2d.Origin, false, 0, TextHeight, Font).Width;
            e.Display.Draw2dText(text, color, new Point2d(right - Reach - Gap - width, y + (TextHeight / 2.0)), false, TextHeight, Font);
        }
    }
}
