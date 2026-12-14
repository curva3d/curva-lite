using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws straight walls, each from the end of the last one, or makes them from curves.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a01")]
public sealed class WallCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Wall";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            using ObjectPrompt ask = new(doc, ObjectKind.Wall, mode);
            PointAnswer first = ask.Ask("Start of wall", null, false, null, "FromCurves");
            // Walls that are drawn stay, also when the command is cancelled.
            while (first.At is { } start && Draw(ask, start, first.Level))
            {
                first = ask.Ask("Start of wall", null, false, null, "FromCurves");
            }
            if (first.Option is not null)
            {
                new ObjectsFromCurves(ask.Model, ObjectKind.Wall, ask.Settings, ask.Form, ask.Preview).Run();
            }
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <summary>Draw walls from this point on. The answer is whether the user may want to start somewhere else.</summary>
    private static bool Draw(ObjectPrompt ask, Point3d start, double level)
    {
        Units units = ask.Model.Units;
        while (true)
        {
            Guid id = Guid.NewGuid();
            System.Text.Json.Nodes.JsonObject To(Point3d end) =>
                Edits.AddWall(id, units.Metres(start), units.Metres(end), ask.OnPlane(level));
            PointAnswer next = ask.Ask("Next point", start, false, (preview, to, _) => preview.Show(To(to), id));
            if (next.At is not { } end)
            {
                return !next.IsCancelled;
            }
            if (ask.Make(To(end)))
            {
                start = end;
            }
        }
    }
}
