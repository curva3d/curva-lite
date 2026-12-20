using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Brings what does not follow by itself up to date: drawings, spaces and tables. It updates the selected objects, or
/// everything when none is selected. Made of the same steps as the commands of each kind, as one undo step.
/// </summary>
[System.Runtime.InteropServices.Guid("390a7886-b3c4-4ed0-b380-98c836f80719")]
public sealed class UpdateCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Update";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (!doc.Objects.GetSelectedObjects(false, false).Any() && mode == RunMode.Interactive)
        {
            // Nothing selected: the user may pick objects. Enter means all of them.
            using GetObject get = new() { SubObjectSelect = false, GeometryFilter = ObjectType.AnyObject };
            get.SetCommandPrompt("Select objects to update, or press Enter for all");
            get.AcceptNothing(true);
            if (get.GetMultiple(1, 0) == GetResult.Object)
            {
                foreach (ObjRef picked in get.Objects())
                {
                    doc.Objects.Select(picked.ObjectId, true);
                }
            }
        }
        RhinoObject[] selected = [.. doc.Objects.GetSelectedObjects(false, false)];
        Result result = Updating.All(doc, selected);
        if (result == Result.Nothing)
        {
            RhinoApp.WriteLine("Nothing in the selection needs updating.");
        }
        doc.Views.Redraw();
        return result;
    });
}
