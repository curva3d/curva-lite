using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws straight walls, each from the end of the last one, or makes them from curves.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a01")]
public sealed class WallCommand : Command
{
    private const string Undo = "Undo", Close = "Close";

    /// <inheritdoc/>
    public override string EnglishName => "Wall";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.FromStarts(doc, mode, ObjectKind.Wall, Draw);

    /// <summary>Draw walls from this point on. The answer is whether the user may want to start somewhere else.</summary>
    private static bool Draw(ObjectPrompt ask, Point3d start, double level)
    {
        Units units = ask.Model.Units;
        List<Point3d> points = [start];
        // The wall to each point after the first.
        List<Guid> walls = [];
        while (true)
        {
            Guid id = Guid.NewGuid();
            JsonObject To(Point3d end) => Edits.DrawWall(id, units.Metres(points[^1]), units.Metres(end), ask.OnPlane(level));
            PointAnswer next = ask.Ask(
                "Next point", points[^1], false, (preview, to, _) => preview.Show(To(to), id), points.Count > 2 ? [Close, Undo] : [Undo]);
            switch (next.Option)
            {
                case Close when ask.Make(To(start)):
                    // A closed run is done, and a question for another start would only be in the way.
                    return false;
                case Close:
                    continue;
                case Undo when walls.Count == 0:
                    // Only the start is there, so that is asked again.
                    return true;
                case Undo when ask.Make(Edits.Delete([walls[^1]])):
                    points.RemoveAt(points.Count - 1);
                    walls.RemoveAt(walls.Count - 1);
                    continue;
            }
            if (next.At is not { } end)
            {
                return !next.IsCancelled;
            }
            if (ask.Make(To(end)))
            {
                points.Add(end);
                walls.Add(id);
                if (walls.Count > 2 && end.DistanceTo(start) <= ask.Model.Doc.ModelAbsoluteTolerance)
                {
                    return false;
                }
            }
        }
    }
}
