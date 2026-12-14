using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws beams, each between two points that can have different heights, or makes them from curves.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a22")]
public sealed class BeamCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Beam";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            using ObjectPrompt ask = new(doc, ObjectKind.Beam, mode);
            PointAnswer first = ask.Ask("Start of beam", null, false, null, "FromCurves");
            while (first.At is { } start && Draw(ask, start))
            {
                first = ask.Ask("Start of beam", null, false, null, "FromCurves");
            }
            if (first.Option is not null)
            {
                new ObjectsFromCurves(ask.Model, ObjectKind.Beam, ask.Settings, ask.Form, ask.Preview).Run();
            }
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <summary>Draw one beam from this point. The answer is whether the user may want another one.</summary>
    private static bool Draw(ObjectPrompt ask, Point3d start)
    {
        Guid id = Guid.NewGuid();
        Units units = ask.Model.Units;
        JsonObject To(Point3d end) => Edits.AddMember(ObjectKind.Beam, id, units.Metres(start), units.Metres(end), ask.Settings);
        if (ask.Ask("End of beam", start, false, (preview, to, _) => preview.Show(To(to), id)).At is not { } end)
        {
            return false;
        }
        ask.Make(To(end));
        return true;
    }
}
