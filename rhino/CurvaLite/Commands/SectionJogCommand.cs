using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// What <c>SectionAddJog</c> and <c>SectionRemoveJog</c> ask in the same way: one section line, then one click near its line. The command ends after it, as tried in VisualARQ 3.2.
/// </summary>
public abstract class SectionJogCommand : Command
{
    private protected abstract bool IsAdding { get; }

    /// <summary>Make the change for a click. Places are in metres.</summary>
    private protected abstract System.Text.Json.Nodes.JsonObject Make(Guid id, double[] near);

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        // The line may be selected already.
        Guid? line = doc.Objects.GetSelectedObjects(false, false).Where(o => ObjectRecord.Read(o)?.Kind == ObjectKind.Section)
            .Select(o => (Guid?)o.Id).FirstOrDefault();
        if (line is null)
        {
            using GetObject pick = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
            pick.SetCommandPrompt("Select a section line");
            pick.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item)?.Kind == ObjectKind.Section);
            if (pick.Get() != GetResult.Object)
            {
                return Result.Cancel;
            }
            line = pick.Object(0).ObjectId;
        }
        if (Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        Units units = model.Units;
        // As in VisualARQ 3.2: one point, and the command ends. For the next jog it is run again.
        using GetPoint get = new();
        get.SetCommandPrompt(IsAdding ? "Select point, near the line, where the jog goes" : "Select point, near the jog to remove");
        if (get.Get() != GetResult.Point)
        {
            return Result.Cancel;
        }
        model.Edit(Make(line.Value, units.Metres(get.Point())));
        doc.Views.Redraw();
        return Result.Success;
    });
}
