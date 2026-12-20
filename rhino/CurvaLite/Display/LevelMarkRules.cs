using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Where the level marks are: in the parallel views that look straight along the horizon, and at the height of each level
/// on screen. The clicks of the set-level command use the same heights.
/// </summary>
internal static class LevelMarkRules
{
    /// <summary>How close a click must be to a mark, in pixels, to pick its level.</summary>
    public const double ClickReach = 12;

    /// <summary>A parallel view that looks horizontally: front, back, left and right. Top, bottom and perspective views are not.</summary>
    public static bool IsElevation(RhinoViewport view) =>
        view.IsParallelProjection && Math.Abs(view.CameraDirection.Z) < 1e-9;

    /// <summary>Whether the marks are drawn in a view: the switch is on, the view is not printed, and the view is an elevation.</summary>
    public static bool Draws(bool isOn, bool isPrinting, RhinoViewport view) => isOn && !isPrinting && IsElevation(view);

    /// <summary>The screen height of a level, for a height in model units.</summary>
    public static double ScreenY(RhinoViewport view, double modelZ) => view.WorldToClient(new Point3d(0, 0, modelZ)).Y;

    /// <summary>The level whose mark is nearest to a click in an elevation view, if it is close enough.</summary>
    public static LevelPlace? Nearest(RhinoDoc doc, RhinoViewport view, Point2d click)
    {
        if (!IsElevation(view) || LevelStore.Find(doc) is not { } levels)
        {
            return null;
        }
        double unit = Units.Of(doc).Scale;
        LevelPlace? nearest = null;
        double gap = ClickReach;
        foreach ((_, _, LevelPlace place) in LevelNames.All(levels))
        {
            double distance = Math.Abs(ScreenY(view, place.Z * unit) - click.Y);
            if (distance <= gap)
            {
                (nearest, gap) = (place, distance);
            }
        }
        return nearest;
    }
}
