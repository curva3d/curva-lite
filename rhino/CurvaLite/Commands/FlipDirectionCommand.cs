using CurvaLite.Core;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Turns walls, curtain walls, beams and railings round, and doors and windows half round in their place.</summary>
[System.Runtime.InteropServices.Guid("868dd45c-cbdb-49d8-a5e7-3635c3d1a6e7")]
public sealed class FlipDirectionCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "FlipDirection";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid[] picked = ToolPicking.Objects(
            doc, "Select objects to flip", k => ToolPicking.HasPath(k) || k is ObjectKind.Door or ObjectKind.Window);
        if (picked.Length == 0 || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        model.Edit(ToolEdits.Flip(picked));
        doc.Views.Redraw();
        return Result.Success;
    });
}
