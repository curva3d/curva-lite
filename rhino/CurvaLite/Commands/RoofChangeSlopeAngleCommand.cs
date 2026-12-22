using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Gives the slopes of roofs one angle. A height that decided the slope is let go, as the angle decides it now.</summary>
[System.Runtime.InteropServices.Guid("c1d8f5a2-7a3b-4e0e-9a41-5b6f0d2e8c03")]
public sealed class RoofChangeSlopeAngleCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofChangeSlopeAngle";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid[] roofs = ObjectPicking.Several(doc, ObjectKind.Roof);
        if (roofs.Length == 0 || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        using GetNumber get = new();
        get.SetCommandPrompt("Slope angle in degrees");
        get.SetLowerLimit(1, false);
        get.SetUpperLimit(80, false);
        if (get.Get() != GetResult.Number)
        {
            return Result.Cancel;
        }
        model.Edit(Edits.Change(ObjectKind.Roof, roofs, "slope", get.Number()), Edits.Change(ObjectKind.Roof, roofs, "height", null));
        doc.Views.Redraw();
        return Result.Success;
    });
}
