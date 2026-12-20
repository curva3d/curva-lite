using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws slabs as rectangles, or makes them from closed curves or level surfaces, one after the other until Enter.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0d")]
public sealed class FloorSlabCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "FloorSlab";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Slab, mode);
        // The next slabs are made in the way that was chosen.
        ask.InWays(way =>
        {
            switch (way)
            {
                case MakingWay.First:
                    return DrawRectangles(ask);
                case MakingWay.OnEdge:
                    while (DrawOnEdge(ask))
                    {
                    }
                    return null;
                default:
                    new ObjectsFromAreas(ask, ObjectKind.Slab, way == MakingWay.FromSurface).RunUntilDone();
                    return null;
            }
        });
        return Result.Success;
    });

    /// <summary>Draw one slab after the other between two corners.</summary>
    /// <returns>The way to go on in, or null when the user is done.</returns>
    private static string? DrawRectangles(ObjectPrompt ask)
    {
        while (true)
        {
            PointAnswer first = ask.Ask(
                "First corner of slab", null, false, null, MakingWay.OnEdge, MakingWay.FromCurves, MakingWay.FromSurface);
            if (first.At is not { } from || !DrawRectangle(ask, first, from))
            {
                return first.Option;
            }
        }
    }

    /// <summary>A rectangle between two opposite corners.</summary>
    /// <returns>Whether the user may want another one.</returns>
    private static bool DrawRectangle(ObjectPrompt ask, PointAnswer first, Point3d from)
    {
        Units units = ask.Model.Units;
        double[] along = [first.Axis.X, first.Axis.Y];
        Guid id = Guid.NewGuid();
        JsonObject To(Point3d to) =>
            Edits.AddSlab(id, Edits.Rectangle(units.Metres(from), units.Metres(to), along), ask.OnPlane(first.Level));
        return Finish(ask, "Opposite corner", from, To);
    }

    /// <summary>A rectangle from one edge and its width.</summary>
    /// <returns>Whether the user may want another one.</returns>
    private static bool DrawOnEdge(ObjectPrompt ask)
    {
        PointAnswer first = ask.Ask("Start of edge", null, false, null);
        if (first.At is not { } start || ask.Ask("End of edge", start, true, null).At is not { } end)
        {
            return false;
        }
        Units units = ask.Model.Units;
        Guid id = Guid.NewGuid();
        JsonObject To(Point3d width) => Edits.AddSlab(
            id, Edits.RectangleOnEdge(units.Metres(start), units.Metres(end), units.Metres(width)), ask.OnPlane(first.Level));
        return Finish(ask, "Width", end, To);
    }

    /// <summary>Ask for the last point and make the slab. One that cannot be made does not end the command.</summary>
    private static bool Finish(ObjectPrompt ask, string prompt, Point3d from, Func<Point3d, JsonObject> to)
    {
        if (ask.Ask(prompt, from, false, (preview, at, _) => preview.Show(to(at))).At is not { } last)
        {
            return false;
        }
        ask.Make(to(last));
        return true;
    }
}
