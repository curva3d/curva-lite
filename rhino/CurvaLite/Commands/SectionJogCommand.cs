using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// What <c>SectionAddJog</c> and <c>SectionRemoveJog</c> ask in the same way: one section line, then clicks near its line until
/// Enter. Each click is one undo step.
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
        int count = 0;
        while (true)
        {
            using GetPoint get = new();
            get.SetCommandPrompt(IsAdding ? "Click near the line, where the jog goes. Enter ends" : "Click near the jog to remove. Enter ends");
            get.AcceptNothing(true);
            if (get.Get() != GetResult.Point)
            {
                return count > 0 ? Result.Success : Result.Cancel;
            }
            model.Edit(Make(line.Value, units.Metres(get.Point())));
            count++;
            doc.Views.Redraw();
        }
    });
}
