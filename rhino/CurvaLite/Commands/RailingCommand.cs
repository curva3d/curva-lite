using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws a railing along the points that the user clicks, or makes one from each open curve.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a2a")]
public sealed class RailingCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Railing";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Railing, mode);
        Result result = Result.Success;
        ask.InWays(way =>
        {
            if (way == MakingWay.FromCurves)
            {
                new ObjectsFromCurves(ask, ObjectKind.Railing).RunUntilDone();
                result = Result.Success;
                return null;
            }
            PointAnswer first = ask.Ask("Start of railing", null, false, null, MakingWay.FromCurves);
            result = first.At is { } start ? Draw(ask, start) : Result.Cancel;
            // Enter or Esc after a railing ends the command; each railing is made and undone on its own.
            while (result == Result.Success)
            {
                PointAnswer next = ask.Ask("Start of railing", null, false, null);
                if (next.At is not { } again)
                {
                    break;
                }
                result = Draw(ask, again);
            }
            return first.Option;
        });
        return result;
    });

    private static Result Draw(ObjectPrompt ask, Point3d start)
    {
        Units units = ask.Model.Units;
        List<double[]> points = [units.Metres(start)];
        Guid id = Guid.NewGuid();
        JsonObject To(params double[][] more) => Edits.AddRailing(id, points.Concat(more), ask.Settings);
        Point3d last = start;
        while (true)
        {
            string prompt = points.Count == 1 ? "Next point" : "Next point. Press Enter to finish the railing";
            PointAnswer next = ask.Ask(prompt, last, points.Count == 1, (preview, to, _) =>
            {
                preview.Show(To(units.Metres(to)));
                if (preview.Error is not null && points.Count > 1)
                {
                    // Where the cursor cannot be the next point, what is there already stays in sight.
                    preview.Show(To());
                }
                preview.Measure(last, to);
            });
            if (next.IsCancelled || (next.At is null && points.Count == 1))
            {
                return Result.Cancel;
            }
            if (next.At is not { } at)
            {
                return ask.Make(To()) ? Result.Success : Result.Failure;
            }
            if (ask.IsPossible(To(units.Metres(at))))
            {
                points.Add(units.Metres(at));
                last = at;
            }
        }
    }
}
