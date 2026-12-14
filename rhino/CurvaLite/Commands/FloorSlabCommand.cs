using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws a slab as a rectangle, or makes slabs from closed curves or level surfaces.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0d")]
public sealed class FloorSlabCommand : Command
{
    private const string OnEdge = "3Point", FromCurves = "FromCurves", FromSurface = "FromSurface";

    /// <inheritdoc/>
    public override string EnglishName => "FloorSlab";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            using ObjectPrompt ask = new(doc, ObjectKind.Slab, mode);
            PointAnswer first = ask.Ask("First corner of slab", null, false, null, OnEdge, FromCurves, FromSurface);
            if (first.Option is FromCurves or FromSurface)
            {
                new ObjectsFromAreas(ask, ObjectKind.Slab, first.Option == FromSurface).Run();
                return Result.Success;
            }
            return (first.Option == OnEdge ? DrawOnEdge(ask) : DrawRectangle(ask, first)) is { } slab && !ask.Make(slab)
                ? Result.Failure : Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <summary>A rectangle between two opposite corners. Nothing when the user stops.</summary>
    private static JsonObject? DrawRectangle(ObjectPrompt ask, PointAnswer first)
    {
        if (first.At is not { } from)
        {
            return null;
        }
        Units units = ask.Model.Units;
        double[] along = [first.Axis.X, first.Axis.Y];
        Guid id = Guid.NewGuid();
        JsonObject To(Point3d to) =>
            Edits.AddSlab(id, Edits.Rectangle(units.Metres(from), units.Metres(to), along), ask.OnPlane(first.Level));
        return ask.Ask("Opposite corner", from, false, (preview, to, _) => preview.Show(To(to))).At is { } corner ? To(corner) : null;
    }

    /// <summary>A rectangle from one edge and its width. Nothing when the user stops.</summary>
    private static JsonObject? DrawOnEdge(ObjectPrompt ask)
    {
        PointAnswer first = ask.Ask("Start of edge", null, false, null);
        if (first.At is not { } start || ask.Ask("End of edge", start, true, null).At is not { } end)
        {
            return null;
        }
        Units units = ask.Model.Units;
        Guid id = Guid.NewGuid();
        JsonObject To(Point3d width) => Edits.AddSlab(
            id, Edits.RectangleOnEdge(units.Metres(start), units.Metres(end), units.Metres(width)), ask.OnPlane(first.Level));
        return ask.Ask("Width", end, false, (preview, to, _) => preview.Show(To(to))).At is { } side ? To(side) : null;
    }
}
