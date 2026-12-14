using System.Drawing;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Hides what is above the cut plane of a view and what is on its hidden levels. The clipping planes are only there
/// while the view is drawn, so the document has no objects for them. A floor plan also gets the lines between the
/// layers of walls and the swing of doors: the first are on top of the wall, and the second are in no solid.
/// </summary>
internal sealed class CutConduit : DisplayConduit
{
    private readonly List<(Point3d[][] Lines, Color Color)> drawn = [];

    /// <summary>How low and how high objects are. Rhino gives an object that changed another serial number.</summary>
    private readonly Dictionary<uint, (double Low, double High)> heights = [];

    private (int Revision, double Z) lastCut;
    private Dictionary<Guid, Point3d[][]> found = [];

    /// <summary>The lines of the cut of the view that is drawn now.</summary>
    private Dictionary<Guid, Point3d[][]> lines = [];

    private Band[]? bands;
    private List<int> planes = [];
    private bool hidesLevels;
    private bool hasPlanes;
    private bool isDrawingPart;

    public CutConduit() => RhinoDoc.InstanceDefinitionTableEvent += (_, _) => heights.Clear();

    /// <inheritdoc/>
    protected override void PreDrawObjects(DrawEventArgs e)
    {
        drawn.Clear();
        lines = [];
        bands = e.RhinoDoc is { } document ? LevelViews.Bands(document, e.Viewport) : null;
        if (bands is null || e.RhinoDoc is not { } doc)
        {
            return;
        }
        hidesLevels = LevelViews.HiddenText(e.Viewport) is not null;
        if (bands.Length > 0)
        {
            planes = Clip(e.Display, new Band(bands[0].Low, bands[^1].High));
        }
        hasPlanes = true;
        bool isPlan = LevelViews.IsPlan(e.Viewport);
        if (isPlan && LevelViews.Cut(doc, e.Viewport) is { } level && bands.Any(b => b.High == level.CutZ * Units.Of(doc).Scale))
        {
            lines = Find(Models.Find(doc), level.CutZ);
        }
    }

    /// <summary>Rhino only comes here with what is really visible in this view.</summary>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (bands is null || isDrawingPart || e.RhinoObject is not { } item || PreviewConduit.Hides(item.Id))
        {
            return;
        }
        // Rhino also comes here with what is inside a block, at the heights of its definition. The block itself decides.
        if (item.Attributes.IsInstanceDefinitionObject || !e.DrawObject || !DrawParts(e, item))
        {
            return;
        }
        if (hasPlanes && lines.TryGetValue(item.Id, out Point3d[][]? own))
        {
            drawn.Add((own, item.Attributes.DrawColor(item.Document, e.Viewport.Id)));
        }
    }

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (bands is null)
        {
            return;
        }
        // Previews, control points and the gumball can be where something is hidden, and must stay visible.
        Unclip(e.Display, planes);
        planes = [];
        hasPlanes = false;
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

    /// <summary>
    /// Draw an object only where the view shows it. All clipping planes together leave one piece of the heights, so an
    /// object that crosses a hidden level is drawn once for each piece, with planes of its own.
    /// </summary>
    /// <returns>Whether any of it can be seen.</returns>
    private bool DrawParts(DrawObjectEventArgs e, RhinoObject item)
    {
        if (!hidesLevels && hasPlanes)
        {
            return true;
        }
        (double low, double high) = HeightsOf(item);
        Band[] parts = [.. bands!.Where(b => IsIn(b, low, high))];
        if (parts.Length == 0)
        {
            e.DrawObject = false;
            return false;
        }
        // The planes of the whole view do the outer limits already.
        bool fits = parts.Length == 1 && (IsAbove(low, parts[0].Low) || (hasPlanes && parts[0] == bands![0]))
            && (IsBelow(high, parts[0].High) || (hasPlanes && parts[0] == bands![^1]));
        if (fits)
        {
            return true;
        }
        isDrawingPart = true;
        try
        {
            foreach (Band part in parts)
            {
                List<int> own = Clip(e.Display, part);
                e.Display.DrawObject(item);
                if (item.IsSelected(false) > 0)
                {
                    DrawEdges(e.Display, item, Transform.Identity);
                }
                Unclip(e.Display, own);
            }
        }
        finally
        {
            isDrawingPart = false;
        }
        // Rhino takes this back when it draws a part, so it comes last.
        e.DrawObject = false;
        return true;
    }

    /// <summary>Draw the edges of a selected object in their colour. Rhino does not when an object is drawn from here.</summary>
    private static void DrawEdges(DisplayPipeline display, RhinoObject item, Transform place)
    {
        if (item is InstanceObject block)
        {
            foreach (RhinoObject part in block.InstanceDefinition.GetObjects())
            {
                DrawEdges(display, part, place * block.InstanceXform);
            }
            return;
        }
        Color color = Rhino.ApplicationSettings.AppearanceSettings.SelectedObjectColor;
        display.PushModelTransform(place);
        switch (item.Geometry)
        {
            case Brep brep:
                display.DrawBrepWires(brep, color);
                break;
            case Extrusion extrusion:
                display.DrawExtrusionWires(extrusion, color);
                break;
            case Mesh mesh:
                display.DrawMeshWires(mesh, color);
                break;
            case Curve curve:
                display.DrawCurve(curve, color);
                break;
        }
        display.PopModelTransform();
    }

    /// <summary>
    /// Whether something between these heights is in a band, for more than its edge. Something flat belongs to the level
    /// that it lies on.
    /// </summary>
    private static bool IsIn(Band band, double low, double high) =>
        !(band.High is { } top && IsAbove(low, top)) && (!(band.Low is { } bottom && IsBelow(high, bottom)) || IsAbove(low, band.Low));

    private static bool IsAbove(double z, double? limit) => limit is not { } l || z > l || LevelViews.IsSame(l, z);

    private static bool IsBelow(double z, double? limit) => limit is not { } l || z < l || LevelViews.IsSame(l, z);

    private (double Low, double High) HeightsOf(RhinoObject item)
    {
        if (!heights.TryGetValue(item.RuntimeSerialNumber, out (double, double) range))
        {
            BoundingBox box = item.Geometry?.GetBoundingBox(true) ?? BoundingBox.Unset;
            range = box.IsValid ? (box.Min.Z, box.Max.Z) : (double.NegativeInfinity, double.PositiveInfinity);
            heights[item.RuntimeSerialNumber] = range;
        }
        return range;
    }

    private static List<int> Clip(DisplayPipeline display, Band band)
    {
        List<int> added = [];
        if (band.Low is { } low)
        {
            added.Add(display.AddClippingPlane(new Point3d(0, 0, low), Vector3d.ZAxis));
        }
        if (band.High is { } high)
        {
            added.Add(display.AddClippingPlane(new Point3d(0, 0, high), -Vector3d.ZAxis));
        }
        return added;
    }

    private static void Unclip(DisplayPipeline display, List<int> added)
    {
        foreach (int plane in Enumerable.Reverse(added))
        {
            display.RemoveClippingPlane(plane);
        }
    }

    /// <summary>The lines from the core, asked again when the model or the cut is another one than last time.</summary>
    private Dictionary<Guid, Point3d[][]> Find(DocumentModel? model, double z)
    {
        (int Revision, double Z) cut = (model?.Revision ?? 0, z);
        if (cut != lastCut)
        {
            lastCut = cut;
            found = model is null ? [] : model.Core.CutLines(z)
                .ToDictionary(c => c.Id, c => model.Units.Lines(model.Units.Place(c.Frame), c.Lines));
        }
        return found;
    }
}
