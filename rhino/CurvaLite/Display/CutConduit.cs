using System.Drawing;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Hides what is above the cut plane of a view. The plane is only there while the view is drawn, so the document has
/// no object for it. A floor plan also gets the lines between the layers of walls and the swing of doors: the first
/// are on top of the wall, and the second are in no solid.
/// </summary>
internal sealed class CutConduit : DisplayConduit
{
    private readonly List<(Point3d[][] Lines, Color Color)> drawn = [];
    private (int Revision, double Z) lastCut;
    private Dictionary<Guid, Point3d[][]> lines = [];
    private int? plane;

    /// <inheritdoc/>
    protected override void PreDrawObjects(DrawEventArgs e)
    {
        drawn.Clear();
        plane = null;
        if (e.RhinoDoc is not { } doc || LevelViews.Cut(doc, e.Viewport) is not { } level)
        {
            return;
        }
        double z = level.CutZ * Units.Of(doc).Scale;
        plane = e.Display.AddClippingPlane(new Point3d(0, 0, z), -Vector3d.ZAxis);
        Find(LevelViews.IsPlan(e.Viewport) ? Models.Find(doc) : null, level.CutZ);
    }

    /// <summary>Rhino only comes here with what is really visible in this view.</summary>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (plane is not null && e.RhinoObject is { } item && lines.TryGetValue(item.Id, out Point3d[][]? found)
            && !PreviewConduit.Hides(item.Id))
        {
            drawn.Add((found, item.Attributes.DrawColor(item.Document, e.Viewport.Id)));
        }
    }

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (plane is not { } index)
        {
            return;
        }
        // Previews, control points and the gumball can be above the cut and must stay visible.
        e.Display.RemoveClippingPlane(index);
        plane = null;
        e.Display.PushDepthTesting(false);
        foreach ((Point3d[][] all, Color color) in drawn)
        {
            foreach (Point3d[] line in all)
            {
                e.Display.DrawPolyline(line, color, 1);
            }
        }
        e.Display.PopDepthTesting();
    }

    /// <summary>Get the lines from the core, when the model or the cut is another one than last time.</summary>
    private void Find(DocumentModel? model, double z)
    {
        (int Revision, double Z) cut = (model?.Revision ?? 0, z);
        if (cut == lastCut)
        {
            return;
        }
        lastCut = cut;
        lines = [];
        if (model is not null)
        {
            Units units = model.Units;
            lines = model.Core.CutLines(z).ToDictionary(c => c.Id, c => units.Lines(units.Place(c.Frame), c.Lines));
        }
    }
}
