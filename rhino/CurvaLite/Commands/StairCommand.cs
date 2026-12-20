using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws a stair: its foot, and then each place where a flight ends and the stair turns.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a27")]
public sealed class StairCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Stair";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Stair, mode);
        PointAnswer first = ask.Ask("Start of stair, at its foot", null, false, null);
        return first.At is { } start ? Draw(ask, start, first.Level, mode == RunMode.Interactive) : Result.Cancel;
    });

    private static Result Draw(ObjectPrompt ask, Point3d start, double level, bool isInteractive)
    {
        Units units = ask.Model.Units;
        LevelList levels = LevelStore.Of(ask.Model.Doc).List;
        double[] foot = [start.X / units.Scale, start.Y / units.Scale, level / units.Scale];
        List<double[]> turns = [];
        Guid id = Guid.NewGuid();
        JsonObject To(double[]? towards) => Edits.AddStair(id, foot, turns, towards, levels, ask.Settings);
        Point3d last = start;
        while (true)
        {
            double[]? cursor = null;
            PointAnswer next = ask.Ask("End of flight. Press Enter to finish the stair", last, false, (preview, to, _) =>
            {
                cursor = units.Metres(to);
                preview.Show(To(cursor));
            });
            if (next.IsCancelled)
            {
                return Result.Cancel;
            }
            if (next.At is not { } at)
            {
                // A script has no cursor, but the mouse can lie on a view.
                if (!WantsToGoOn(ask, foot, turns, levels, isInteractive))
                {
                    return Result.Cancel;
                }
                if (ask.Make(To(isInteractive ? cursor : null)))
                {
                    return Result.Success;
                }
                if (!isInteractive)
                {
                    return Result.Failure;
                }
                continue;
            }
            turns.Add(units.Metres(at));
            if (!ask.IsPossible(To(null)))
            {
                turns.RemoveAt(turns.Count - 1);
                continue;
            }
            if (ask.Model.Core.StairFacts(ask.Settings, foot, turns, levels).IsFull)
            {
                if (!WantsToGoOn(ask, foot, turns, levels, isInteractive))
                {
                    return Result.Cancel;
                }
                return ask.Make(To(null)) ? Result.Success : Result.Failure;
            }
            last = at;
        }
    }

    /// <summary>
    /// When the style has the comfort rule on and this stair breaks it, says so and asks whether to go on. A script has no question:
    /// the stair is made and the command line says it.
    /// </summary>
    private static bool WantsToGoOn(ObjectPrompt ask, double[] foot, List<double[]> turns, LevelList levels, bool isInteractive)
    {
        if (ask.Model.Core.StairFacts(ask.Settings, foot, turns, levels).Note is not { } note)
        {
            return true;
        }
        RhinoApp.WriteLine(note);
        if (!isInteractive)
        {
            return true;
        }
        using Rhino.Input.Custom.GetOption get = new();
        get.SetCommandPrompt("This stair breaks the comfort rule. Make it anyway?");
        get.AcceptNothing(false);
        int yes = get.AddOption("Yes");
        get.AddOption("No");
        return get.Get() == Rhino.Input.GetResult.Option && get.OptionIndex() == yes;
    }
}
