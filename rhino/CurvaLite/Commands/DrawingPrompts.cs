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

/// <summary>What the commands that draw objects and make drawings ask and do in the same way.</summary>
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
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Rhino would hide this from the user and stop the command without a word.
            RhinoApp.WriteLine($"Curva Lite could not finish: {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            return Result.Failure;
        }
    }

    /// <summary>Draw objects on lines: ask where one starts until the user presses Enter, or make them from curves.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="mode">How the command runs.</param>
    /// <param name="kind">What is drawn.</param>
    /// <param name="draw">
    /// Draws from a point, with the height of its construction plane. It answers whether the user may want to start somewhere else.
    /// What is drawn stays, also when the command is cancelled.
    /// </param>
    public static Result FromStarts(RhinoDoc doc, RunMode mode, ObjectKind kind, Func<ObjectPrompt, Point3d, double, bool> draw, bool fromSurfaces = false) => Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, kind, mode);
        string[] ways = fromSurfaces ? [MakingWay.FromCurves, MakingWay.FromSurfaces] : [MakingWay.FromCurves];
        PointAnswer Start() => ask.Ask($"Start of {kind.Words().ToLowerInvariant()}", null, false, null, ways);
        ask.InWays(way =>
        {
            if (way == MakingWay.FromCurves)
            {
                new ObjectsFromCurves(ask, kind).RunUntilDone();
                return null;
            }
            if (way == MakingWay.FromSurfaces)
            {
                new ObjectsFromSurfaces(ask).RunUntilDone();
                return null;
            }
            PointAnswer first = Start();
            while (first.At is { } start && draw(ask, start, first.Level))
            {
                first = Start();
            }
            return first.Option;
        });
        return Result.Success;
    });

    /// <summary>A drawing lies flat on the construction plane, also when the point was snapped to something above it.</summary>
    private static Transform Place(RhinoViewport view, Point3d at)
    {
        Plane plane = view.ConstructionPlane();
        plane.Origin = plane.ClosestPoint(at);
        return Transform.PlaneToPlane(Plane.WorldXY, plane);
    }

    private static Line[] Placed(Line[] lines, Transform place) => [.. lines.Select(l => new Line(place * l.From, place * l.To))];

    /// <summary>The straight pieces of a curve, for a preview.</summary>
    internal static IEnumerable<Line> Lines(Curve curve)
    {
        if (!curve.TryGetPolyline(out Polyline line))
        {
            double step = curve.GetBoundingBox(false).Diagonal.Length / 200;
            line = curve.ToPolyline(step, RhinoMath.ToRadians(10), 0, 0)?.ToPolyline() ?? [];
        }
        return line.GetSegments() ?? [];
    }
}
