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
/// the lines between the layers of walls, the swing of doors, the arrow and numbers of stairs, and the lines of beams and
/// stairs above the cut: the first are on top of the wall, and the others are in no solid that is shown. Solids that are cut open are filled.
/// </summary>
internal sealed class CutConduit : DisplayConduit
{
    /// <summary>On an ordinary screen of 96 dots in an inch.</summary>
    private const double PixelsPerMillimetre = 96 / 25.4;

    private readonly List<PlanLine> drawn = [];

    /// <summary>Objects that more than one piece shows or that a limit cuts, to draw once for each piece after all others.</summary>
    private readonly List<(RhinoObject Item, Piece[] Parts)> later = [];
    private readonly PlanLines lines = new();

    /// <summary>The cut plane of the floor plan that is drawn now, or null in another view.</summary>
    private Limit? planCut;
    private ColumnCover columns = ColumnCover.None;

    /// <summary>What the view can cut open.</summary>
    private readonly Dictionary<Guid, RhinoObject> cut = [];

    private Piece[]? pieces;
    private Limit[] around = [];
    private List<int> planes = [];
    private bool hidesLevels;
    private bool hasPlanes;

    /// <summary>Whether Rhino is done with all passes, and only draws what is selected once more, on top.</summary>
    private bool isOnTop;

    /// <summary>
    /// Whether the mode draws in several passes, as Rendered and Arctic do. They draw no edges of solids, and lines get a
    /// lighter colour than a fill.
    /// </summary>
    private bool hasPasses;
    private bool isDrawingPart;

    /// <summary>Lines of a floor plan, dashed for what is above the cut, and texts.</summary>
    private sealed record PlanLine(Point3d[][] Lines, Color Color, Dashes? Dashes, Text3d[] Texts);

    /// <inheritdoc/>
    protected override void PreDrawObjects(DrawEventArgs e)
    {
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            Begin(e);
        }
        finally
        {
            Spent[0] += System.Diagnostics.Stopwatch.GetTimestamp() - began;
        }
    }

    private void Begin(DrawEventArgs e)
    {
        // Some display modes begin twice before they end once.
        hasPasses = hasPlanes || (hasPasses && !isOnTop);
        Unclip(e.Display, planes);
        planes = [];
        hasPlanes = isOnTop = false;
        later.Clear();
        drawn.Clear();
        planCut = null;
        columns = ColumnCover.None;
        cut.Clear();
        pieces = e.RhinoDoc is { } document ? SeenSpace.In(document, e.Viewport) : null;
        if (pieces is null || e.RhinoDoc is not { } doc)
        {
            return;
        }
        hidesLevels = LevelViews.HiddenText(e.Viewport) is not null;
        around = SeenSpace.Around(pieces);
        ClipAll(e.Display);
        bool isPlan = LevelViews.IsPlan(e.Viewport);
        if (isPlan && LevelViews.Cut(doc, e.Viewport) is { } level
            && Array.Find(around, l => l.Keeps.Z < 0 && l.Place == -level.CutZ * Units.Of(doc).Scale) is { } plane)
        {
            planCut = plane;
            DocumentModel? model = Models.Find(doc);
            lines.Find(model, level);
            columns = ColumnCover.In(e.Viewport, model, plane, o => SeenSpace.Of(o, e.Viewport, pieces).Length > 0);
        }
    }

    /// <summary>Rhino only comes here with what is really visible in this view.</summary>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            Each(e);
        }
        finally
        {
            Spent[1] += System.Diagnostics.Stopwatch.GetTimestamp() - began;
        }
    }

    private void Each(DrawObjectEventArgs e)
    {
        if (pieces is null || isDrawingPart || e.RhinoObject is not { } item || PreviewConduit.Hides(item.Id))
        {
            return;
        }
        // Rhino also comes here with what is inside a block, at the heights of its definition. The block itself decides.
        if (item.Attributes.IsInstanceDefinitionObject || !e.DrawObject)
        {
            return;
        }
        if (!hasPlanes && !isOnTop)
        {
            // Some display modes draw curves and hatches in a pass of their own, after the end of the others.
            ClipAll(e.Display);
        }
        if (!DrawParts(e, item))
        {
            return;
        }
        PlanLine[] own = planCut is not null && lines.Cut.TryGetValue(item.Id, out Point3d[][]? found)
            ? [new(columns.Outside(found), ColorOf(item, e.Viewport), null, lines.Texts.GetValueOrDefault(item.Id, []))] : [];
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
            DrawOwnCuts(e.RhinoDoc, e.Display, lines.Own.Where(o => o.Wall == item.Id || o.Id == item.Id));
        }
    }

    /// <summary>Milliseconds spent in each part of drawing, for the test of speed.</summary>
    internal static readonly long[] Spent = new long[6];

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            Finish(e);
        }
        finally
        {
            Spent[2] += System.Diagnostics.Stopwatch.GetTimestamp() - began;
        }
    }

    private void Finish(DrawEventArgs e)
    {
        if (pieces is null)
        {
            return;
        }
        long mark = System.Diagnostics.Stopwatch.GetTimestamp();
        DrawLater(e.Display);
        Spent[3] += System.Diagnostics.Stopwatch.GetTimestamp() - mark;
        // Previews, control points and the gumball can be where something is hidden, and must stay visible.
        Unclip(e.Display, planes);
        planes = [];
        hasPlanes = false;
        FillCuts(e.Display, cut.Values);
        if (planCut is not null)
        {
            drawn.AddRange(Above(e.RhinoDoc, e.Viewport));
        }
        DrawLines(e.Display, drawn);
        drawn.Clear();
        DrawOwnCuts(e.RhinoDoc, e.Display, lines.Own);
    }

    /// <inheritdoc/>
    protected override void DrawForeground(DrawEventArgs e) => isOnTop = true;

    private void ClipAll(DisplayPipeline display)
    {
        planes = Clip(display, around);
        hasPlanes = true;
    }

    /// <summary>What shows above the cut, such as beams, stairs and slabs. Rhino does not ask about those one by one, as nothing of them is in front of the planes.</summary>
    private IEnumerable<PlanLine> Above(RhinoDoc doc, RhinoViewport view)
    {
        if (lines.Above.Count == 0)
        {
            yield break;
        }
        OverheadLook look = OverheadLook.Of(doc);
        double[]? pattern = look.Pattern(doc);
        Dashes? chosen = pattern is { Length: > 0 } ? new Dashes([.. pattern.Select(l => Math.Max(1, l * PixelsPerMillimetre))]) : null;
        foreach ((Guid id, Point3d[][] own) in lines.Above)
        {
            if (Models.Find(doc) is { } model && model.Block(id) is { } item && Joints.IsVisible(item, view))
            {
                Dashes usual = model.Get(id)?.Kind == ObjectKind.Beam ? Dashes.DashDot : Dashes.Dashed;
                Color color = item.IsSelected(false) > 0 ? ColorOf(item, view) : look.OnScreen ?? ColorOf(item, view);
                yield return new(own, color, pattern is null ? usual : chosen, []);
            }
        }
    }

    /// <summary>
    /// Draw the doors, windows and openings that are cut at a height of their own, where everything else is cut. Those wholly above the cut
    /// are drawn in no other way.
    /// </summary>
    private void DrawOwnCuts(RhinoDoc doc, DisplayPipeline display, IEnumerable<PlacedCut> all)
    {
        if (planCut is not { } plane || Models.Find(doc) is not { } model)
        {
            return;
        }
        foreach (PlacedCut own in all)
        {
            if (model.Block(own.Id) is not { } item || !Joints.IsVisible(item, display.Viewport))
            {
                continue;
            }
            Limit at = plane with { Point = plane.Point - new Vector3d(0, 0, own.Shift) };
            (RhinoObject Item, CutFace Face)[] faces = CutFaces.Of([item], at);
            List<int> sides = Clip(display, [.. around.Where(l => l.Keeps.Z == 0)]);
            display.PushModelTransform(Joints.Forwards(plane, Units.Of(doc)) * Transform.Translation(0, 0, own.Shift));
            Draw(display, [.. faces.Select(f => (f.Item, f.Face, Open(f.Item, f.Face, at, display.Viewport, null)))]);
            display.PopModelTransform();
            Unclip(display, sides);
            DrawLines(display, [new(own.Swing, ColorOf(item, display.Viewport), null, [])]);
        }
    }

    /// <summary>The holes of what is cut at a height of its own, as empty as the paper.</summary>
    private static void DrawHoles(DisplayPipeline display, (RhinoObject Item, CutFace Face)[] faces)
    {
        foreach ((RhinoObject item, CutFace face) in faces.Where(f => f.Face.Holes.Length > 0))
        {
            DrawFill(display, face.Holes, Rhino.ApplicationSettings.AppearanceSettings.ViewportBackgroundColor);
            display.DrawLines(face.HoleEdges, ColorOf(item, display.Viewport), 1);
        }
    }

    /// <summary>Draw the lines of a floor plan on top of everything. A live section also ends them.</summary>
    private void DrawLines(DisplayPipeline display, IReadOnlyCollection<PlanLine> all)
    {
        if (all.Count == 0)
        {
            return;
        }
        List<int> sides = Clip(display, [.. around.Where(l => l.Keeps.Z == 0)]);
        display.PushDepthTesting(false);
        foreach ((Point3d[][] own, Color color, Dashes? dashes, Text3d[] texts) in all)
        {
            foreach (Point3d[] line in own)
            {
                if (dashes is not null)
                {
                    display.DrawLines(line.Zip(line.Skip(1)).SelectMany(l => dashes.Of(new Line(l.First, l.Second), display.Viewport)), color, 1);
                }
                else
                {
                    display.DrawPolyline(line, color, 1);
                }
            }
            Array.ForEach(texts, t => display.Draw3dText(t, color));
        }
        display.PopDepthTesting();
        Unclip(display, sides);
    }

    /// <summary>
    /// Fill what is cut open: at the cut plane, at a hidden level, and on every side of a live section that the view looks at. Each face lies in
    /// one of the planes of a piece, so it is drawn without that one and the others limit it. A plan shows the cut of a stair
    /// as a line, so there it is not filled.
    /// </summary>
    private void FillCuts(DisplayPipeline display, IReadOnlyCollection<RhinoObject> items)
    {
        long mark = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            FillCutsInner(display, items);
        }
        finally
        {
            Spent[4] += System.Diagnostics.Stopwatch.GetTimestamp() - mark;
        }
    }

    private void FillCutsInner(DisplayPipeline display, IReadOnlyCollection<RhinoObject> items)
    {
        foreach (Piece piece in pieces!)
        {
            foreach (Limit limit in piece.Limits.Where(l => l.IsFacing(display.Viewport)))
            {
                (RhinoObject Item, CutFace Face)[] faces = limit == planCut ? CutFaces.Of(items.Where(IsFilledInPlan), limit, lines.Holes) : CutFaces.Of(items, limit);
                if (faces.Length == 0)
                {
                    continue;
                }
                List<int> others = Clip(display, [.. piece.Limits.Where(l => l != limit)]);
                SameHatch? same = SameHatch.In(faces);
                DrawHoles(display, faces);
                ILookup<bool, (RhinoObject Item, CutFace Face)> sorted = faces.ToLookup(f => ObjectRecord.Read(f.Item)?.Kind == ObjectKind.Column);
                Draw(display, [.. sorted[false].Select(f => (f.Item, f.Face, Open(f.Item, f.Face, limit, display.Viewport, same)))]);
                foreach ((RhinoObject item, CutFace face) in faces.Where(f => f.Face.Layers.Length > 0))
                {
                    display.DrawLines(face.Layers, ColorOf(item, display.Viewport), 1);
                }
                if (sorted[true].Any())
                {
                    // A column can stand in a wall. Both are cut in the same plane, and the column covers the wall.
                    display.PushModelTransform(Joints.Forwards(limit, Units.Of(faces[0].Item.Document)));
                    Draw(display, [.. sorted[true].Select(f => (f.Item, f.Face, Open(f.Item, f.Face, limit, display.Viewport, same)))]);
                    display.PopModelTransform();
                }
                Unclip(display, others);
            }
        }
    }

    /// <summary>A plan shows the cut of a stair as a line, and what has a cut of its own is drawn apart.</summary>
    private bool IsFilledInPlan(RhinoObject item) => ObjectRecord.Read(item)?.Kind != ObjectKind.Stair && !Array.Exists(lines.Own, o => o.Id == item.Id);

    /// <summary>The outline of a face without what is left out of it, and the lines to what joins it.</summary>
    private (Line[] Outline, Line[] Between) Open(
        RhinoObject item, CutFace face, Limit limit, RhinoViewport view, SameHatch? same)
    {
        (Line[] outline, Line[] between) = Joints.Open(item, face, limit, view);
        if (same is not null)
        {
            Transform flat = Transform.PlaneToPlane(CutPart.FrameOf(limit), Plane.WorldXY);
            flat.TryGetInverse(out Transform back);
            outline = [.. same.Outside(item.Id, outline.Select(l => new Line(flat * l.From, flat * l.To))).Select(l => new Line(back * l.From, back * l.To))];
        }
        return limit == planCut && ObjectRecord.Read(item)?.Kind == ObjectKind.Wall ? (columns.Outside(outline), between) : (outline, between);
    }

    private void Draw(DisplayPipeline display, (RhinoObject Item, CutFace Face, (Line[] Outline, Line[] Between) Edges)[] faces)
    {
        foreach ((RhinoObject item, CutFace face, (Line[] _, Line[] between)) in faces)
        {
            Color fill = Lighter(ColorOf(item, display.Viewport));
            (CutPart Part, CutLook? Look)[] parts = [.. face.Parts.Select(p => (p, p.Look))];
            if (Array.TrueForAll(parts, p => p.Look is null))
            {
                DrawFill(display, face.Fills, fill);
            }
            else
            {
                DrawHatched(display, item, parts, fill);
            }
            if (!hasPasses)
            {
                // Rhino draws a line in the middle of the end of a wall, and it can lie exactly in the cut. This goes over it.
                display.DrawLines(between, fill, 2);
            }
        }
        foreach ((RhinoObject item, CutFace face, (Line[] outline, Line[] _)) in faces)
        {
            (bool hasOutline, Color? own, double width) = CutLook.OutlineOf([.. face.Parts.Select(p => p.Look)]);
            if (hasOutline)
            {
                Color color = ColorOf(item, display.Viewport);
                display.DrawLines(outline, item.IsSelected(false) > 0 ? color : own ?? color, Math.Max(1, (int)Math.Round(2 * width)));
            }
        }
    }

    /// <summary>The same colour on every side, whatever the light.</summary>
    private static void DrawFill(DisplayPipeline display, Mesh[] fills, Color color)
    {
        using DisplayMaterial material = new(Color.Black) { Emission = color, Specular = Color.Black };
        Array.ForEach(fills, m => display.DrawMeshShaded(m, material));
    }

    /// <summary>Each solid with its own hatch. All fills come first, as one can lie under the hatch of the next.</summary>
    private static void DrawHatched(DisplayPipeline display, RhinoObject item, (CutPart Part, CutLook? Look)[] parts, Color light)
    {
        bool isSelected = item.IsSelected(false) > 0;
        Color Own(CutPart part) => isSelected ? ColorOf(item, display.Viewport) : PartLooks.Colour(part.Part.Attributes, item, display.Viewport);
        foreach ((CutPart part, CutLook? look) in parts)
        {
            DrawFill(display, part.Fills, look switch
            {
                null or { Mode: SectionBackgroundFillMode.Viewport, IsSolid: false } => light,
                { IsSolid: true } => isSelected ? Own(part) : look.Lines ?? Own(part),
                { Mode: SectionBackgroundFillMode.SolidColor } => look.Back ?? Own(part),
                // As on paper. Else one would look into the object, which is hollow for Rhino.
                _ => Rhino.ApplicationSettings.AppearanceSettings.ViewportBackgroundColor,
            });
        }
        foreach ((CutPart part, CutLook? look) in parts)
        {
            if (look is null or { IsSolid: true })
            {
                continue;
            }
            Color color = isSelected ? Own(part) : look.Lines ?? Own(part);
            foreach (GeometryBase line in part.Hatch(look))
            {
                if (line is Curve curve)
                {
                    display.DrawCurve(curve, color, 1);
                }
                else if (line is Hatch hatch)
                {
                    display.DrawHatch(hatch, color, Color.Empty);
                }
            }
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
        if (SectionViews.Hides(item, e.Viewport) || PlanHidden.Hides(item, e.Viewport))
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
        // An object that is kept whole by all other limits of its piece is left to Rhino, and one that is cut is only clipped
        // against the limits that cut it.
        Limit[][] cutting = [.. parts.Select(p => p.Cutting(item, done))];
        if (parts.Length == 1 && cutting[0].Length == 0)
        {
            return true;
        }
        if (hasPlanes && IsPlain(item, e.Viewport))
        {
            // The planes change once for each piece, after the other objects, and not once for each object.
            later.Add((item, [.. parts]));
            e.DrawObject = false;
            return true;
        }
        isDrawingPart = true;
        try
        {
            foreach (Limit[] limits in cutting)
            {
                List<int> own = Clip(e.Display, limits);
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

    /// <summary>
    /// Whether an object can be drawn later than the others without a change: not selected, not see-through, not a block
    /// (which can have looks of its own), and in a mode that has no transparency of its own.
    /// </summary>
    private static bool IsPlain(RhinoObject item, RhinoViewport view) =>
        item is not InstanceObject && item.IsSelected(false) == 0 && !item.IsLocked
        && view.DisplayMode.EnglishName is not ("Ghosted" or "X-Ray")
        && !(item.GetMaterial(true)?.Transparency > 0);

    private void DrawLater(DisplayPipeline display)
    {
        if (later.Count == 0)
        {
            return;
        }
        Limit[] done = hasPlanes ? around : [];
        isDrawingPart = true;
        try
        {
            foreach (Piece piece in pieces!)
            {
                (RhinoObject Item, Piece[] Parts)[] mine = [.. later.Where(l => Array.IndexOf(l.Parts, piece) >= 0)];
                if (mine.Length == 0)
                {
                    continue;
                }
                List<int> own = Clip(display, [.. piece.Limits.Where(l => Array.IndexOf(done, l) < 0)]);
                foreach ((RhinoObject item, _) in mine)
                {
                    display.DrawObject(item);
                }
                Unclip(display, own);
            }
        }
        finally
        {
            isDrawingPart = false;
            later.Clear();
        }
    }

    /// <summary>Draw the edges of a selected object in their colour. Rhino does not when an object is drawn from here.</summary>
    private static void DrawEdges(DisplayPipeline display, RhinoObject item, Transform place)
    {
        if (item is InstanceObject block)
        {
            foreach (RhinoObject part in PartLooks.Shown(block))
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
}
