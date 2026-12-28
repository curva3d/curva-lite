using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Curves walls through a point of their arc, with their ends where they are, or turns curved walls straight again. The
/// point is on the arc; any point off the line between the ends makes the arc through it.
/// </summary>
[System.Runtime.InteropServices.Guid("8b1f7245-88cd-4738-9f3a-858137e38c2e")]
public sealed class CurveWallCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "CurveWall";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid[] picked = ToolPicking.Objects(doc, "Select walls to curve", k => k == ObjectKind.Wall);
        if (picked.Length == 0 || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        GetPoint get = new();
        get.SetCommandPrompt("Point on the arc of the walls, or Straight to turn them straight");
        get.AddOption("Straight");
        switch (get.Get())
        {
            case GetResult.Point:
                model.Edit([.. picked.Select(id => Edits.CurveWall(id, model.Units.Metres(get.Point())))]);
                break;
            case GetResult.Option:
                model.Edit([.. picked.Select(id => Edits.CurveWall(id, null))]);
                break;
            default:
                return Result.Cancel;
        }
        doc.Views.Redraw();
        return Result.Success;
    });
}
