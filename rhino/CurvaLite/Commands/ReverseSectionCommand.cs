using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Turns the viewing direction of section lines around.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a08")]
public sealed class ReverseSectionCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ReverseSection";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false, GroupSelect = true };
        get.SetCommandPrompt("Section lines to turn around");
        get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item)?.Kind == ObjectKind.Section);
        if (get.GetMultiple(1, 0) != GetResult.Object || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        try
        {
            model.Edit(Edits.ReverseSections(get.Objects().Select(o => o.ObjectId)));
            doc.Views.Redraw();
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }
}
