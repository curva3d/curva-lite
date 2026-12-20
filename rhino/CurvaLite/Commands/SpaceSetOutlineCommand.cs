using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace CurvaLite.Commands;

/// <summary>Gives a space another room, or the outline of a closed curve or a level surface. Everything else stays.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a33")]
public sealed class SpaceSetOutlineCommand : Command
{
    private const string FromCurve = "FromCurve", FromSurface = "FromSurface";

    /// <inheritdoc/>
    public override string EnglishName => "SpaceSetOutline";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        SelectedBefore before = new(doc);
        if (ObjectPicking.One(doc, ObjectKind.Space) is not { } space || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        using PreviewConduit preview = new(doc);
        JsonObject Room(Point3d at) => SpaceEdits.SetOutline(space, SpaceEdits.Room(model.Units.Metres(at)), SpatialElements.Around(doc));
        using PreviewGetPoint get = new("Point in the room", preview, (shown, to, _) => shown.Show(Room(to)));
        get.AddOption(FromCurve);
        int surface = get.AddOption(FromSurface);
        JsonObject? edit = get.Get() switch
        {
            GetResult.Point => Room(get.Point()),
            GetResult.Option => FromShape(doc, space, get.OptionIndex() == surface, before, preview),
            _ => null,
        };
        preview.Clear();
        if (edit is null)
        {
            return Result.Cancel;
        }
        model.Edit(edit);
        doc.Views.Redraw();
        if (model.Get(space) is { Space.Rings.Length: 0 })
        {
            RhinoApp.WriteLine(SpaceCommand.NotClosed);
        }
        return Result.Success;
    });

    private static JsonObject? FromShape(RhinoDoc doc, Guid space, bool isSurface, SelectedBefore before, PreviewConduit preview)
    {
        FlatAreas areas = new(doc, true);
        // The space stays on its floor, so the curve can be at any height.
        JsonObject? Change(IEnumerable<GeometryBase> shapes) => areas.Of(shapes) is [{ } one]
            ? SpaceEdits.SetOutline(space, SpaceEdits.Outline(one.Area), SpatialElements.Around(doc)) : null;
        void Show()
        {
            preview.Show(Change(CurvePicking.Selected(doc)) is { } edit ? [edit] : []);
            doc.Views.Redraw();
        }
        GeometryBase[] picked = CurvePicking.Pick(
            doc, isSurface ? "Select one level surface" : "Select one closed curve",
            isSurface ? ObjectType.Surface : ObjectType.Curve, before, null, preview, Show, true);
        if (picked.Length == 0)
        {
            return null;
        }
        JsonObject? change = Change(picked);
        if (change is null)
        {
            RhinoApp.WriteLine(areas.Skipped.Message() ?? (isSurface ? "Select only one surface." : "Select only one curve."));
        }
        return change;
    }
}
