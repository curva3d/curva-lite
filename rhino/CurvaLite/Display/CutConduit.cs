using System.Drawing;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Hides what a view does not show: what is above its cut plane, on its hidden levels and outside its live section. The
/// clipping planes are only there while the view is drawn, so the document has no objects for them. A floor plan also gets
/// the lines between the layers of walls and the swing of doors: the first are on top of the wall, and the second are in
/// no solid. In a live section, what is cut is filled.
/// </summary>
internal sealed class CutConduit : DisplayConduit
{
    private readonly List<(Point3d[][] Lines, Color Color)> drawn = [];

    private (int Revision, double Z) lastCut;
    private Dictionary<Guid, Point3d[][]> found = [];

    /// <summary>The lines of the cut of the view that is drawn now.</summary>
    private Dictionary<Guid, Point3d[][]> lines = [];

    /// <summary>What a live section can cut.</summary>
    private readonly Dictionary<Guid, RhinoObject> cut = [];

    private Piece[]? pieces;
    private Limit[] around = [];
    private List<int> planes = [];
    private bool hidesLevels;
    private bool isSection;
    private bool hasPlanes;
    private bool isDrawingPart;

    /// <inheritdoc/>
    protected override void PreDrawObjects(DrawEventArgs e)
    {
        drawn.Clear();
        lines = [];
        cut.Clear();
        pieces = e.RhinoDoc is { } document ? SeenSpace.In(document, e.Viewport) : null;
        if (pieces is null || e.RhinoDoc is not { } doc)
        {
            return;
        }
        hidesLevels = LevelViews.HiddenText(e.Viewport) is not null;
        around = SeenSpace.Around(pieces);
        planes = Clip(e.Display, around);
        isSection = SectionViews.Live(doc, e.Viewport) is not null;
        hasPlanes = true;
        bool isPlan = LevelViews.IsPlan(e.Viewport);
        if (isPlan && LevelViews.Cut(doc, e.Viewport) is { } level
            && around.Any(l => l.Keeps.Z < 0 && l.Place == -level.CutZ * Units.Of(doc).Scale))
        {
            lines = Find(Models.Find(doc), level.CutZ);
        }
    }

    /// <summary>Rhino only comes here with what is really visible in this view.</summary>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (pieces is null || isDrawingPart || e.RhinoObject is not { } item || PreviewConduit.Hides(item.Id))
        {
            return;
        }
        // Rhino also comes here with what is inside a block, at the heights of its definition. The block itself decides.
        if (item.Attributes.IsInstanceDefinitionObject || !e.DrawObject || !DrawParts(e, item))
        {
            return;
        }
        if (isSection && hasPlanes)
        {
            cut[item.Id] = item;
        }
        else if (isSection)
        {
            // Rhino draws what is selected after everything else.
            FillCuts(e.Display, [item]);
        }
        if (hasPlanes && lines.TryGetValue(item.Id, out Point3d[][]? own))
        {
            drawn.Add((own, item.Attributes.DrawColor(item.Document, e.Viewport.Id)));
        }
    }

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (pieces is null)
        {
            return;
        }
        // Previews, control points and the gumball can be where something is hidden, and must stay visible.
        Unclip(e.Display, planes);
        planes = [];
        hasPlanes = false;
        if (isSection)
        {
            FillCuts(e.Display, cut.Values);
        }
        // A live section also ends the lines of a floor plan.
        List<int> sides = Clip(e.Display, [.. around.Where(l => l.Keeps.Z == 0)]);
        e.Display.PushDepthTesting(false);
        foreach ((Point3d[][] all, Color color) in drawn)
        {
            foreach (Point3d[] line in all)
            {
                e.Display.DrawPolyline(line, color, 1);
            }
        }
        e.Display.PopDepthTesting();
        Unclip(e.Display, sides);
    }

    /// <summary>
    /// Fill what the section cuts, also at its ends and where it stops seeing. Each face lies in one of the planes, so it
    /// is drawn without that one and the others limit it.
    /// </summary>
    private void FillCuts(DisplayPipeline display, IReadOnlyCollection<RhinoObject> items)
    {
        foreach (Limit limit in around.Where(l => l.Keeps.Z == 0))
        {
            (RhinoObject Item, CutFace Face)[] faces = CutFaces.Of(items, limit);
            foreach (Piece piece in faces.Length == 0 ? [] : pieces!)
            {
                List<int> others = Clip(display, [.. piece.Limits.Where(l => l != limit)]);
                foreach ((RhinoObject item, CutFace face) in faces)
                {
                    Draw(display, item, face);
                }
                Unclip(display, others);
            }
        }
    }

    private static void Draw(DisplayPipeline display, RhinoObject item, CutFace face)
    {
        Color edge = item.IsSelected(false) > 0 ? Rhino.ApplicationSettings.AppearanceSettings.SelectedObjectColor
            : item.Attributes.DrawColor(item.Document, display.Viewport.Id);
        // The same colour on every side, whatever the light.
        Color fill = Lighter(edge);
        using DisplayMaterial material = new(Color.Black) { Emission = fill, Specular = Color.Black };
        foreach (Mesh mesh in face.Fills)
        {
            display.DrawMeshShaded(mesh, material);
        }
        foreach (Polyline outline in face.Outlines)
        {
            display.DrawPolyline(outline, edge, 2);
        }
    }

    /// <summary>Halfway to white, so that the edge stays visible on it.</summary>
    private static Color Lighter(Color c) => Color.FromArgb((c.R + 255) / 2, (c.G + 255) / 2, (c.B + 255) / 2);

    /// <summary>
    /// Draw an object only where the view shows it. All clipping planes together leave one piece of the heights, so an
    /// object that crosses a hidden level is drawn once for each piece, with planes of its own.
    /// </summary>
    /// <returns>Whether any of it can be seen.</returns>
    private bool DrawParts(DrawObjectEventArgs e, RhinoObject item)
    {
        if (SectionViews.Hides(item, e.Viewport))
        {
            e.DrawObject = false;
            return false;
        }
        if (!hidesLevels && hasPlanes)
        {
            return true;
        }
        Piece[] parts = SeenSpace.Of(item, e.Viewport, pieces!);
        if (parts.Length == 0)
        {
            e.DrawObject = false;
            return false;
        }
        // The planes of the whole view do the outer limits already.
        Limit[] done = hasPlanes ? around : [];
        bool fits = parts.Length == 1 && new Piece([.. parts[0].Limits.Except(done)]).Fits(item);
        if (fits)
        {
            return true;
        }
        isDrawingPart = true;
        try
        {
            foreach (Piece part in parts)
            {
                List<int> own = Clip(e.Display, part.Limits);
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

    private static List<int> Clip(DisplayPipeline display, Limit[] limits) =>
        [.. limits.Select(l => display.AddClippingPlane(l.Point, l.Keeps))];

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
