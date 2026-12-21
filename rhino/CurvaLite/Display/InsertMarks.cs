using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// The mark at the insertion point of a column in a floor plan: a triangle, the two axes of the column, or a circle. It only shows
/// in floor plans, and has the same size on the screen at every zoom.
/// </summary>
internal sealed class InsertMarks : DisplayConduit
{
    /// <summary>The size of the mark on the screen, in pixels.</summary>
    private const double Pixels = 14;

    /// <inheritdoc/>
    protected override void DrawForeground(DrawEventArgs e)
    {
        if (!LevelViews.IsPlan(e.Viewport) || Models.Find(e.RhinoDoc) is not { } model)
        {
            return;
        }
        foreach (Tracked known in model.Objects.Values)
        {
            string? mark = known.Kind == ObjectKind.Column ? known.Record.Settings()["insert_mark"]?.GetValue<string>() : null;
            if (mark is not ("triangle" or "axes" or "circle")
                || e.RhinoDoc.Objects.FindId(known.Record.Id) is not { IsHidden: false } item || PlanHidden.Hides(item, e.Viewport))
            {
                continue;
            }
            Point3d at = model.Units.Point(known.Frame.Origin);
            if (!e.Viewport.GetWorldToScreenScale(at, out double scale) || scale <= 0)
            {
                continue;
            }
            Draw(e.Display, mark, at, Pixels / scale, new Vector3d(known.Frame.XAxis[0], known.Frame.XAxis[1], 0));
        }
    }

    /// <summary>Draw the mark with the given size around the point, turned as the column is.</summary>
    internal static void Draw(DisplayPipeline display, string mark, Point3d at, double size, Vector3d along)
    {
        along.Z = 0;
        if (!along.Unitize())
        {
            along = Vector3d.XAxis;
        }
        Vector3d across = new(-along.Y, along.X, 0);
        System.Drawing.Color colour = System.Drawing.Color.FromArgb(255, 0, 0);
        switch (mark)
        {
            case "triangle":
                Point3d[] corners = [at + (along * size), at + (across * size * 0.8) - (along * size * 0.6), at - (across * size * 0.8) - (along * size * 0.6)];
                display.DrawLine(corners[0], corners[1], colour, 2);
                display.DrawLine(corners[1], corners[2], colour, 2);
                display.DrawLine(corners[2], corners[0], colour, 2);
                break;
            case "axes":
                display.DrawLine(at - (along * size), at + (along * size), colour, 2);
                display.DrawLine(at - (across * size), at + (across * size), colour, 2);
                break;
            case "circle":
                display.DrawCircle(new Circle(new Plane(at, along, across), size), colour, 2);
                break;
        }
    }
}
