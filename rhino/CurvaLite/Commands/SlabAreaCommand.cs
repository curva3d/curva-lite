using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Makes slabs larger or smaller by the areas of closed curves. The curves stay as they are.</summary>
public abstract class SlabAreaCommand : Command
{
    private protected abstract bool IsAdded { get; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        SelectedBefore before = new(doc);
        Guid[] slabs = ObjectPicking.Several(doc, ObjectKind.Slab);
        if (slabs.Length == 0 || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        // What is done is in plan only, so the curves can be at any height and can slope.
        FlatAreas areas = new(doc, canSlope: true);
        JsonObject? Change(IEnumerable<GeometryBase> shapes) =>
            areas.Of(shapes) is { Count: > 0 } found ? Edits.ChangeAreas(slabs, IsAdded, found.Select(a => a.Area)) : null;
        using PreviewConduit preview = new(doc);
        void Show()
        {
            preview.Show(Change(CurvePicking.Selected(doc)) is { } edit ? [edit] : []);
            doc.Views.Redraw();
        }
        GeometryBase[] curves = CurvePicking.Pick(
            doc, IsAdded ? "Select closed curves to add" : "Select closed curves to subtract", ObjectType.Curve, before, null, preview, Show);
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
        if (Message(slabs, model.Edit(change)) is { } message)
        {
            RhinoApp.WriteLine(message);
        }
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>What happened to slabs that the user may not expect, in one line. Null when there is nothing to say.</summary>
    internal static string? Message(Guid[] slabs, Changes changes)
    {
        // The tags of a slab go with it.
        int gone = changes.Removed.Count(slabs.Contains);
        string[] all =
        [
            .. gone switch
            {
                0 => (string[])[],
                1 => ["1 slab was removed, as nothing was left of it."],
                int n => [$"{n} slabs were removed, as nothing was left of them."],
            },
            .. changes.Untouched switch
            {
                0 => (string[])[],
                1 => ["1 curve does not touch a slab, so it changed nothing."],
                int n => [$"{n} curves do not touch a slab, so they changed nothing."],
            },
        ];
        if (all.Length == 0 && changes.Slabs.Length == 0)
        {
            return "The slab covers all of this already, so nothing changed.";
        }
        return all.Length > 0 ? string.Join(" ", all) : null;
    }
}
