using System.Drawing;
using CurvaLite.Core;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Draws the outline of spaces that only plans show, or only other views. An outline that every view shows is an ordinary
/// curve in the block of the space.
/// </summary>
internal sealed class SpaceOutlines : DisplayConduit
{
    /// <inheritdoc/>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (e.RhinoObject is not InstanceObject { Document: { } doc } item || item.Attributes.IsInstanceDefinitionObject || !e.DrawObject
            || Models.Find(doc) is not { } model || model.Get(item.Id) is not { Space: { } space } known
            || !Shows(space, e.Viewport) || PreviewConduit.Hides(item.Id) || !SeenSpace.Shows(item, e.Viewport))
        {
            return;
        }
        Color color = item.IsSelected(false) > 0
            ? Rhino.ApplicationSettings.AppearanceSettings.SelectedObjectColor : item.Attributes.DrawColor(doc, e.Viewport.Id);
        foreach (Point3d[] ring in Of(space, model.Units.Place(known.Frame), model.Units))
        {
            e.Display.DrawPolyline(ring, color, 1);
        }
    }

    /// <summary>Whether this view shows an outline that others do not.</summary>
    internal static bool Shows(DrawnSpace space, RhinoViewport view) =>
        space.OutlineInPlan != space.OutlineElsewhere && LevelViews.IsPlan(view) == space.OutlineInPlan;

    /// <summary>The outline in the model, just above the hatch.</summary>
    private static Point3d[][] Of(DrawnSpace space, Transform place, Units units) =>
        units.Lines(place * Transform.Translation(0, 0, 0.002 * units.Scale), space.Rings);
}
