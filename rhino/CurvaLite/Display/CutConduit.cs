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
/// no solid. Solids that are cut open are filled.
/// </summary>
internal sealed class CutConduit : DisplayConduit
{
    private readonly List<(Point3d[][] Lines, Color Color)> drawn = [];

    private (int Revision, double Z) lastCut;
    private Dictionary<Guid, Point3d[][]> lastLines = [];

    /// <summary>The lines of the cut of the view that is drawn now.</summary>
    private Dictionary<Guid, Point3d[][]> lines = [];

    /// <summary>What the view can cut open.</summary>
    private readonly Dictionary<Guid, RhinoObject> cut = [];

    private Piece[]? pieces;
    private Limit[] around = [];
    private List<int> planes = [];
    private bool hidesLevels;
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
        (Point3d[][] Lines, Color Color)[] own = lines.TryGetValue(item.Id, out Point3d[][]? found)
            ? [(found, ColorOf(item, e.Viewport))] : [];
        if (hasPlanes)
        {
            cut[item.Id] = item;
            drawn.AddRange(own);
        }
        else
        {
            // Rhino draws what is selected after everything else.
            FillCuts(e.Display, [item]);
            DrawLines(e.Display, own);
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
        FillCuts(e.Display, cut.Values);
        DrawLines(e.Display, drawn);
    }

    /// <summary>Draw the lines of a floor plan on top of everything. A live section also ends them.</summary>
    private void DrawLines(DisplayPipeline display, IReadOnlyCollection<(Point3d[][] Lines, Color Color)> all)
    {
        if (all.Count == 0)
        {
            return;
        }
        List<int> sides = Clip(display, [.. around.Where(l => l.Keeps.Z == 0)]);
        display.PushDepthTesting(false);
        foreach ((Point3d[][] own, Color color) in all)
        {
            foreach (Point3d[] line in own)
            {
                display.DrawPolyline(line, color, 1);
            }
        }
        display.PopDepthTesting();
        Unclip(display, sides);
    }

    /// <summary>
    /// Fill what is cut open: at the cut plane, at a hidden level, and on every side of a live section. Each face lies in
    /// one of the planes of a piece, so it is drawn without that one and the others limit it.
    /// </summary>
    private void FillCuts(DisplayPipeline display, IReadOnlyCollection<RhinoObject> items)
    {
        foreach (Piece piece in pieces!)
        {
            foreach (Limit limit in piece.Limits)
            {
                (RhinoObject Item, CutFace Face)[] faces = CutFaces.Of(items, limit);
                if (faces.Length == 0)
                {
                    continue;
                }
                List<int> others = Clip(display, [.. piece.Limits.Where(l => l != limit)]);
                Draw(display, [.. faces.Select(f => (f.Item, f.Face, Joints.Open(f.Item, f.Face, limit, display.Viewport)))]);
                foreach ((RhinoObject item, CutFace face) in faces.Where(f => f.Face.Layers.Length > 0))
                {
                    display.DrawLines(Joints.InFrontOf(limit, face.Layers, Units.Of(item.Document)), ColorOf(item, display.Viewport), 1);
                }
                Unclip(display, others);
            }
        }
    }

    private static void Draw(DisplayPipeline display, (RhinoObject Item, CutFace Face, (Line[] Outline, Line[] Between) Edges)[] faces)
    {
        foreach ((RhinoObject item, CutFace face, (Line[] _, Line[] between)) in faces)
        {
            // The same colour on every side, whatever the light.
            Color fill = Lighter(ColorOf(item, display.Viewport));
            using DisplayMaterial material = new(Color.Black) { Emission = fill, Specular = Color.Black };
            foreach (Mesh mesh in face.Fills)
            {
                display.DrawMeshShaded(mesh, material);
            }
            // Rhino draws a line in the middle of the end of a wall, and it can lie exactly in the cut. This goes over it.
            display.DrawLines(between, fill, 2);
        }
        foreach ((RhinoObject item, CutFace _, (Line[] outline, Line[] _)) in faces)
        {
            display.DrawLines(outline, ColorOf(item, display.Viewport), 2);
        }
    }

    private static Color ColorOf(RhinoObject item, RhinoViewport view) => item.IsSelected(false) > 0
        ? Rhino.ApplicationSettings.AppearanceSettings.SelectedObjectColor : item.Attributes.DrawColor(item.Document, view.Id);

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
            lastLines = model is null ? [] : model.Core.CutLines(z)
                .ToDictionary(c => c.Id, c => model.Units.Lines(model.Units.Place(c.Frame), c.Lines));
        }
        return lastLines;
    }
}
