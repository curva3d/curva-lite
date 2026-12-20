using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws curtain walls, each between two points, or makes them from curves.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a2c")]
public sealed class CurtainWallCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "CurtainWall";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.FromStarts(doc, mode, ObjectKind.CurtainWall, Draw, fromSurfaces: true);

    /// <summary>Draw one from this point. The answer is whether the user may want another one.</summary>
    private static bool Draw(ObjectPrompt ask, Point3d start, double level)
    {
        Guid id = Guid.NewGuid();
        Units units = ask.Model.Units;
        JsonObject To(Point3d end) => Edits.AddWall(id, units.Metres(start), units.Metres(end), ask.OnPlane(level), ObjectKind.CurtainWall);
        if (ask.Ask("End of curtain wall", start, false, (preview, to, _) => preview.Show(To(to), id)).At is not { } end)
        {
            return false;
        }
        ask.Make(To(end));
        return true;
    }
}
