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
        Rectangles draw = new(ask);
        // The next slabs are made in the way that was chosen.
        ask.InWays(way =>
        {
            switch (way)
            {
                case MakingWay.First:
                    return draw.BetweenCorners();
                case MakingWay.OnEdge:
                    draw.OnEdges();
                    return null;
                default:
                    draw.Forget();
                    new ObjectsFromAreas(ask, ObjectKind.Slab, way == MakingWay.FromSurface).RunUntilDone();
                    return null;
            }
        });
        return Result.Success;
    });

    /// <summary>Draws rectangles. The first point of one that is not finished is also the first in another way.</summary>
    private sealed class Rectangles(ObjectPrompt ask)
    {
        private PointAnswer? given;

        /// <summary>Draw one slab after the other between two corners.</summary>
        /// <returns>The way to go on in, or null when the user is done.</returns>
        public string? BetweenCorners()
        {
            while (true)
            {
                PointAnswer first = First("First corner of slab", MakingWay.OnEdge, MakingWay.FromCurves, MakingWay.FromSurface);
                if (first.At is not { } from || !DrawBetween(first, from))
                {
                    return first.Option;
                }
            }
        }

        /// <summary>Draw one slab after the other from an edge and a width.</summary>
        public void OnEdges()
        {
            while (DrawOnEdge())
            {
            }
        }

        /// <summary>Start with a new point. Curves and surfaces have no use for one.</summary>
        public void Forget() => given = null;

        /// <summary>The first point: the one that is there already, or else the one that the user gives.</summary>
        private PointAnswer First(string prompt, params string[] others)
        {
            PointAnswer first = given ?? ask.Ask(prompt, null, false, null, others);
            given = first.At is null ? null : first;
            return first;
        }

        /// <returns>Whether the user may want another one.</returns>
        private bool DrawBetween(PointAnswer first, Point3d from)
        {
            Units units = ask.Model.Units;
            double[] along = [first.Axis.X, first.Axis.Y];
            Guid id = Guid.NewGuid();
            JsonObject To(Point3d to) =>
                Edits.AddSlab(id, Edits.Rectangle(units.Metres(from), units.Metres(to), along), ask.OnPlane(first.Level));
            return Finish("Opposite corner", from, first.Level, To);
        }

        /// <returns>Whether the user may want another one.</returns>
        private bool DrawOnEdge()
        {
            PointAnswer first = First("Start of edge");
            if (first.At is not { } start || ask.Ask("End of edge", start, true, null).At is not { } end)
            {
                return false;
            }
            Units units = ask.Model.Units;
            Guid id = Guid.NewGuid();
            JsonObject To(Point3d width) => Edits.AddSlab(
                id, Edits.RectangleOnEdge(units.Metres(start), units.Metres(end), units.Metres(width)), ask.OnPlane(first.Level));
            return Finish("Width", end, first.Level, To);
        }

        /// <summary>Ask for the last point and make the slab. One that cannot be made does not end the command.</summary>
        private bool Finish(string prompt, Point3d from, double level, Func<Point3d, JsonObject> to)
        {
            if (ask.Ask(prompt, from, false, (preview, at, _) => preview.Show(to(at))).At is not { } last)
            {
                return false;
            }
            given = null;
            if (ask.Make(to(last)))
            {
                ask.TellHeight(from, level);
            }
            return true;
        }
    }
}
