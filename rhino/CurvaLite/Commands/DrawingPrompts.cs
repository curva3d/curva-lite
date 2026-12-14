using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>What the commands that make drawings ask and do in the same way.</summary>
internal static class DrawingPrompts
{
    /// <summary>Make a new drawing, ask where it goes and write it.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="edit">The core's edit for the new drawing.</param>
    public static Result Finish(RhinoDoc doc, System.Text.Json.Nodes.JsonObject edit)
    {
        RhinoApp.SetCommandPromptMessage("Making the drawing. Press Esc to stop");
        if (DrawingMaker.Make(doc, null, edit) is not { } made)
        {
            return Result.Cancel;
        }
        Line[] lines = [.. made.Parts.Select(p => p.Geometry).OfType<Curve>().SelectMany(Lines)];
        using PreviewConduit preview = new(doc);
        // The place depends on the view under the cursor, as each has its own construction plane.
        using PreviewGetPoint get = new("Place of the drawing", preview, null);
        get.Moved += (viewport, to) => preview.Show(Placed(lines, Place(viewport, to)));
        if (get.Get() != GetResult.Point || (get.View() ?? doc.Views.ActiveView)?.ActiveViewport is not { } view)
        {
            return Result.Cancel;
        }
        preview.Clear();
        DrawingBlocks.Add(doc, made.Record, made.Parts, Place(view, get.Point()));
        doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>Run a command and tell the user what is not possible.</summary>
    public static Result Guarded(Func<Result> run)
    {
        try
        {
            return run();
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <summary>A drawing lies flat on the construction plane, also when the point was snapped to something above it.</summary>
    private static Transform Place(RhinoViewport view, Point3d at)
    {
        Plane plane = view.ConstructionPlane();
        plane.Origin = plane.ClosestPoint(at);
        return Transform.PlaneToPlane(Plane.WorldXY, plane);
    }

    private static Line[] Placed(Line[] lines, Transform place) => [.. lines.Select(l => new Line(place * l.From, place * l.To))];

    private static IEnumerable<Line> Lines(Curve curve)
    {
        if (!curve.TryGetPolyline(out Polyline line))
        {
            double step = curve.GetBoundingBox(false).Diagonal.Length / 200;
            line = curve.ToPolyline(step, RhinoMath.ToRadians(10), 0, 0)?.ToPolyline() ?? [];
        }
        return line.GetSegments() ?? [];
    }
}
