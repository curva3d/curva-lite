using System.Drawing;
using CurvaLite.Core;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Draws the outline of spaces that only plans show, or only other views. An outline that every view shows is an ordinary
/// curve in the block of the space. A selected space keeps its colours and gets a wide outline: filled in the colour of what
/// is selected, its label could not be read.
/// </summary>
internal sealed class SpaceOutlines : DisplayConduit
{
    /// <inheritdoc/>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (e.RhinoObject is not InstanceObject { Document: { } doc } item || item.Attributes.IsInstanceDefinitionObject || !e.DrawObject
            || Models.Find(doc) is not { } model || model.Get(item.Id) is not { Space: { } space } known
            || PreviewConduit.Hides(item.Id) || !SeenSpace.Shows(item, e.Viewport))
        {
            return;
        }
        // A room that nothing closes off has no outline, and its label then says that it is selected.
        bool isSelected = item.IsSelected(false) > 0 && space.Rings.Length > 0;
        if (!isSelected && !Shows(space, e.Viewport))
        {
            return;
        }
        Color own = item.Attributes.DrawColor(doc, e.Viewport.Id);
        if (isSelected)
        {
            e.DrawObject = false;
            DrawParts(e.Display, item, own);
        }
        if (Shows(space, e.Viewport))
        {
            Draw(e.Display, Of(space, model.Units.Place(known.Frame), model.Units), own, 1);
        }
    }

    /// <summary>Draw the outline of what is selected on top, as the cut walls of a plan lie over it.</summary>
    protected override void DrawForeground(DrawEventArgs e)
    {
        if (Models.Find(e.RhinoDoc) is not { } model)
        {
            return;
        }
        foreach (RhinoObject item in e.RhinoDoc.Objects.GetSelectedObjects(false, false))
        {
            if (model.Get(item.Id) is { Space: { } space } known && !PreviewConduit.Hides(item.Id) && SeenSpace.Shows(item, e.Viewport))
            {
                Draw(e.Display, Of(space, model.Units.Place(known.Frame), model.Units),
                    Rhino.ApplicationSettings.AppearanceSettings.SelectedObjectColor, 3);
            }
        }
    }

    private static void Draw(DisplayPipeline display, Point3d[][] rings, Color color, int width)
    {
        foreach (Point3d[] ring in rings)
        {
            display.DrawPolyline(ring, color, width);
        }
    }

    /// <summary>Draw a space as it is when it is not selected.</summary>
    private static void DrawParts(DisplayPipeline display, InstanceObject item, Color own)
    {
        display.PushModelTransform(item.InstanceXform);
        foreach (RhinoObject part in item.InstanceDefinition.GetObjects())
        {
            PreviewShapes.Draw(display, part.Geometry, part.Attributes.ColorSource == ObjectColorSource.ColorFromObject ? part.Attributes.ObjectColor : own);
        }
        display.PopModelTransform();
    }

    /// <summary>Whether this view shows an outline that others do not.</summary>
    internal static bool Shows(DrawnSpace space, RhinoViewport view) =>
        space.OutlineInPlan != space.OutlineElsewhere && LevelViews.IsPlan(view) == space.OutlineInPlan;

    /// <summary>The outline in the model, just above the hatch.</summary>
    private static Point3d[][] Of(DrawnSpace space, Transform place, Units units) =>
        units.Lines(place * Transform.Translation(0, 0, 0.002 * units.Scale), space.Rings);
}
