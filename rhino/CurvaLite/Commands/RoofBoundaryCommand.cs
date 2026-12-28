using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// Subtract Boundary or Add Boundary of roofs, as VisualARQ has them: a closed curve taken away from a roof makes a courtyard, or cuts
/// its outline, and added back it fills the courtyard it covers. The core keeps the roof one piece and says why when it cannot. The
/// curves stay as they are.
/// </summary>
public abstract class RoofBoundaryCommand : Command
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
        using PreviewConduit preview = new(doc);
        GeometryBase[] curves = CurvePicking.Pick(
            doc, IsAdded ? "Select closed curves to add as boundary" : "Select closed curves to subtract as boundary",
            ObjectType.Curve, before, null, preview, () => { });
        if (curves.Length == 0)
        {
            return Result.Cancel;
        }
        var found = areas.Of(curves);
        if (areas.Skipped.Message() is { } skipped)
        {
            RhinoApp.WriteLine(skipped);
        }
        if (found is not { Count: > 0 })
        {
            return Result.Failure;
        }
        // Each boundary is one edit, so the core refuses or accepts each with its reason, and the roof stays where it is refused.
        foreach (var area in found)
        {
            model.Edit(Edits.ChangeRoofBoundary(roofs, IsAdded, area.Area));
        }
        doc.Views.Redraw();
        return Result.Success;
    });
}
