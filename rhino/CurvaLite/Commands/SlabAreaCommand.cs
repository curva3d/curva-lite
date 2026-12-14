using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Makes a slab larger or smaller by the areas of closed curves. The curves stay as they are.</summary>
public abstract class SlabAreaCommand : Command
{
    private protected abstract bool IsAdded { get; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        if (PickSlab(doc) is not { } slab || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        FlatAreas areas = new(doc);
        // What is done is in plan only, so the curves can be at any height.
        JsonObject? Change(IEnumerable<GeometryBase> shapes) =>
            areas.Of(shapes) is { Count: > 0 } found ? Edits.ChangeArea(slab, IsAdded, found.Select(a => a.Area)) : null;
        try
        {
            using PreviewConduit preview = new(doc);
            void Show()
            {
                preview.Show(Change(CurvePicking.Selected(doc)) is { } edit ? [edit] : []);
                doc.Views.Redraw();
            }
            GeometryBase[] curves = CurvePicking.Pick(
                doc, IsAdded ? "Select closed curves to add" : "Select closed curves to subtract", ObjectType.Curve, null, preview, Show);
            if (curves.Length == 0)
            {
                return Result.Cancel;
            }
            JsonObject? change = Change(curves);
            if (areas.Skipped.Message() is { } skipped)
            {
                RhinoApp.WriteLine(skipped);
            }
            if (change is null)
            {
                return Result.Failure;
            }
            model.Edit(change);
            doc.Views.Redraw();
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    private static Guid? PickSlab(RhinoDoc doc)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt("Select slab");
        get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item)?.Kind == ObjectKind.Slab);
        return get.Get() == GetResult.Object ? get.Object(0).ObjectId : null;
    }
}
