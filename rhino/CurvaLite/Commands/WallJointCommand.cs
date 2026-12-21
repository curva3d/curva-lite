using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Sets how the walls that meet at a corner are joined: automatic, none, mitre or butt, and the sort order (docs/behaviour/26).</summary>
[System.Runtime.InteropServices.Guid("53ed8f26-695b-4b96-83b6-00d206e0640a")]
public sealed class WallJointCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "WallJoint";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid[] picked = ToolPicking.Objects(doc, "Select all the walls that meet", k => k == ObjectKind.Wall);
        if (picked.Length < 2 || Models.Find(doc) is not { } model)
        {
            if (picked.Length == 1)
            {
                RhinoApp.WriteLine("Select the walls that meet: at least two.");
            }
            return Result.Cancel;
        }
        int kind = 0;
        OptionInteger order = new(1, 1, 720);
        using (GetOption ask = new())
        {
            ask.SetCommandPrompt("Joint of the walls. Press Enter to set it");
            ask.AcceptNothing(true);
            int kindOption = ask.AddOptionList("Kind", ["Automatic", "None", "Mitre", "Butt"], kind);
            ask.AddOptionInteger("SortOrder", ref order);
            for (GetResult result = ask.Get(); result != GetResult.Nothing; result = ask.Get())
            {
                if (result != GetResult.Option)
                {
                    return Result.Cancel;
                }
                if (ask.OptionIndex() == kindOption)
                {
                    kind = ask.Option().CurrentListOptionIndex;
                }
            }
        }
        model.Edit(JointEdits.Choose(model, picked, JointEdits.Kinds[kind], order.CurrentValue));
        doc.Views.Redraw();
        return Result.Success;
    });
}
