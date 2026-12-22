using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// Makes roofs larger or smaller by the areas of closed curves, as far as what is left is still a rectangle. When it is not, or the
/// curve changes nothing, the core says so and the roof stays. The curves stay as they are.
/// </summary>
public abstract class RoofAreaCommand : Command
{
    private protected abstract bool IsAdded { get; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        SelectedBefore before = new(doc);
        Guid[] roofs = ObjectPicking.Several(doc, ObjectKind.Roof);
        if (roofs.Length == 0 || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        // What is done is in plan only, so the curves can be at any height and can slope.
        FlatAreas areas = new(doc, canSlope: true);
        JsonObject? Change(IEnumerable<GeometryBase> shapes) =>
            areas.Of(shapes) is { Count: > 0 } found ? Edits.ChangeRoofAreas(roofs, IsAdded, found.Select(a => a.Area)) : null;
        using PreviewConduit preview = new(doc);
        GeometryBase[] curves = CurvePicking.Pick(
            doc, IsAdded ? "Select closed curves to add" : "Select closed curves to subtract", ObjectType.Curve, before, null, preview, () => { });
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
        // The core refuses what would not leave a rectangle, with the reason, and the roof stays: Guarded says it.
        model.Edit(change);
        doc.Views.Redraw();
        return Result.Success;
    });
}
