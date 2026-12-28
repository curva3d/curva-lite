using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// Draws a stair: its foot, then each place where the stair turns, until Enter. A spiral stair has its centre and the
/// direction of its first step.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a27")]
public sealed class StairCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Stair";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Stair, mode);
        // Each stair starts straight, whatever the one before was.
        foreach (string setting in (string[])["radius", "angle", "clockwise"])
        {
            ask.Settings.Remove(setting);
        }
        PointAnswer first = ask.Ask("Start of stair, at its foot", null, false, null, "Spiral");
        if (first.Option is not null)
        {
            return DrawSpiral(ask, mode == RunMode.Interactive);
        }
        return first.At is { } start ? Draw(ask, start, first.Level, mode == RunMode.Interactive) : Result.Cancel;
    });

    private static Result DrawSpiral(ObjectPrompt ask, bool isInteractive)
    {
        (ask.Settings["radius"], ask.Settings["clockwise"]) = (1.0, false);
        ask.Form?.Refresh();
        PointAnswer middle = ask.Ask("Centre of the spiral stair", null, false, null);
        if (middle.At is not { } centre)
        {
            return Result.Cancel;
        }
        Units units = ask.Model.Units;
        LevelList levels = LevelStore.Of(ask.Model.Doc).List;
        double[] foot = [centre.X / units.Scale, centre.Y / units.Scale, middle.Level / units.Scale];
        Guid id = Guid.NewGuid();
        JsonObject To(List<double[]> turns) => Edits.AddStair(id, foot, turns, null, levels, ask.Settings);
        while (true)
        {
            PointAnswer next = ask.Ask("Direction of the first step", centre, true,
                (preview, to, _) => preview.Show(To([units.Metres(to)])));
            if (next.IsCancelled)
            {
                return Result.Cancel;
            }
            List<double[]> turns = next.At is { } at ? [units.Metres(at)] : [];
            if (!WantsToGoOn(ask, foot, turns, levels, isInteractive))
            {
                return Result.Cancel;
            }
            if (ask.Make(To(turns)))
            {
                return Result.Success;
            }
            if (!isInteractive)
            {
                return Result.Failure;
            }
        }
    }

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
            PointAnswer next = ask.Ask("Next point. Press Enter when done", last, false, (preview, to, _) =>
            {
                cursor = Usable(units.Metres(to));
                preview.Show(To(cursor));
            }, turns.Count > 0 ? ["Undo"] : []);
            if (next.Option is not null)
            {
                turns.RemoveAt(turns.Count - 1);
                last = turns is [.., var back] ? new Point3d(back[0] * units.Scale, back[1] * units.Scale, start.Z) : start;
                continue;
            }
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
            if (at.DistanceTo(last) <= ask.Model.Doc.ModelAbsoluteTolerance)
            {
                RhinoApp.WriteLine("That is the same point. Click elsewhere, or press Enter to finish the stair.");
                continue;
            }
            turns.Add(units.Metres(at));
            if (!ask.IsPossible(To(null)))
            {
                turns.RemoveAt(turns.Count - 1);
                continue;
            }
            // When the steps run out before this point, the stair ends there, as in VisualARQ. Say where.
            if (ask.Model.Core.StairFacts(ask.Settings, foot, turns, levels).EndsAt is { } end)
            {
                RhinoApp.WriteLine($"The steps ran out: the stair ends at {end[0] * units.Scale:0} {end[1] * units.Scale:0}.");
            }
            last = at;
        }
    }

    /// <summary>
    /// The place of the cursor, or null when it is no use. In a perspective view it can lie near the horizon, thousands of
    /// kilometres away, and the stair then ends in the direction of the points that were given.
    /// </summary>
    internal static double[]? Usable(double[] place) => place.All(v => Math.Abs(v) < 1e6) ? place : null;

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
