using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws shed, gable and hip roofs over rectangles, or makes roofs from closed curves, one after the other until Enter.</summary>
[System.Runtime.InteropServices.Guid("c1d8f5a2-7a3b-4e0e-9a41-5b6f0d2e8c01")]
public sealed class RoofCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Roof";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Roof, mode);
        Rectangles draw = new(ask);
        // The next roofs are made in the way that was chosen.
        ask.InWays(way =>
        {
            if (way == MakingWay.FromCurves)
            {
                draw.Forget();
                new ObjectsFromAreas(ask, ObjectKind.Roof, false).RunUntilDone();
                return null;
            }
            if (way == MakingWay.OnEdge)
            {
                draw.OnEdges();
                return null;
            }
            return draw.BetweenCorners();
        });
        return Result.Success;
    });

    /// <summary>Draws rectangles. The first point of one that is not finished is also the first in another way.</summary>
    private sealed class Rectangles(ObjectPrompt ask)
    {
        private PointAnswer? given;

        /// <summary>Draw one roof after the other between two corners.</summary>
        /// <returns>The way to go on in, or null when the user is done.</returns>
        public string? BetweenCorners()
        {
            while (true)
            {
                PointAnswer first = First("First corner of roof", MakingWay.OnEdge, MakingWay.FromCurves);
                if (first.At is not { } from || !DrawBetween(first, from))
                {
                    return first.Option;
                }
            }
        }

        /// <summary>Draw one roof after the other from an edge and a width.</summary>
        public void OnEdges()
        {
            while (DrawOnEdge())
            {
            }
        }

        /// <summary>Start with a new point. Curves have no use for one.</summary>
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
                Edits.AddRoof(id, Edits.Rectangle(units.Metres(from), units.Metres(to), along), ask.OnPlane(first.Level));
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
            JsonObject To(Point3d width) => Edits.AddRoof(
                id, Edits.RectangleOnEdge(units.Metres(start), units.Metres(end), units.Metres(width)), ask.OnPlane(first.Level));
            return Finish("Width", end, first.Level, To);
        }

        /// <summary>Ask for the last point and make the roof. One that cannot be made does not end the command.</summary>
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
