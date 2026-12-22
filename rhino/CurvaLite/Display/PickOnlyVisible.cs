using System.Drawing;
using CurvaLite.Core;
using Rhino;
using Rhino.ApplicationSettings;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Point = System.Drawing.Point;

namespace CurvaLite.Display;

/// <summary>
/// Keeps the mouse off what a view hides, as with Rhino's own clipping planes. Rhino does the picking itself. While it
/// handles a press, the view only reaches as deep as the visible heights under the cursor, and where there are none, the
/// selection filter lets nothing through. What a window or a crossing selected is corrected afterwards.
/// </summary>
internal sealed class PickOnlyVisible : MouseCallback
{
    /// <summary>The smallest depth that a view gets, as a part of how far it is away.</summary>
    private const double Thinnest = 1e-6;

    /// <summary>How much further than the visible heights to look, as a part of the depth of the view.</summary>
    private const double Border = 1e-4;

    private SelectionFilterSettingsState? filter;
    private (double Near, double Far)? depth;
    private DisplayModeDescription? mode;
    private FaceHit[] faces = [];
    private Point? pressed;
    private HashSet<Guid> before = [];
    private readonly PlanLines lines = new();

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseCallbackEventArgs e)
    {
        pressed = null;
        if (Look(e) is not { } look || Handles.Hit(look.Doc, look.Viewport, e.ViewportPoint) is not null)
        {
            return;
        }
        pressed = e.ViewportPoint;
        before = Selected(look.Doc);
        if (e.IsOverGumball() is not Rhino.UI.Gumball.GumballMode.None)
        {
            return;
        }
        if (!Command.InCommand() && (OnCut(look, e.ViewportPoint) ?? OnLineAbove(look, e.ViewportPoint)) is { } item)
        {
            e.Cancel = true;
            Select(look.Doc, item, e.ShiftKeyDown, e.IsCtrlDown());
            return;
        }
        faces = IsShaded(look) && RayAt(look.Viewport, e.ViewportPoint.X, e.ViewportPoint.Y) is { } ray
            ? FaceUnder.Along(look.Doc, look.Viewport, look.Pieces, ray.Line) : [];
        if (faces is not [{ IsSeen: false }, ..] && !Find(look, e.ViewportPoint).HasHidden && !IsOnHiddenSelection(look, e.ViewportPoint))
        {
            // Rhino cannot find anything wrong here, so the view stays as it is.
            return;
        }
        depth = DepthOf(look.Viewport);
        if (look.Viewport.DisplayMode is { DisplayAttributes.ShadingEnabled: true } shaded
            && DisplayModeDescription.GetDisplayMode(DisplayModeDescription.WireframeId) is { } lines)
        {
            // On the screen, Rhino leaves out of a shaded view what is behind the picture that it drew last. That picture has
            // other depths than the view has now.
            mode = shaded;
            look.Viewport.DisplayMode = lines;
        }
        if (Reach(look, e))
        {
            return;
        }
        ReachOnly(look.Viewport, depth.Value);
        depth = null;
        filter = SelectionFilterSettings.GetCurrentState();
        // There is no filter for nothing, so this is one for something that is not here.
        SelectionFilterSettings.GlobalGeometryFilter =
            look.Doc.Lights.Count > 0 ? ObjectType.ClipPlane : ObjectType.Light;
        SelectionFilterSettings.Enabled = true;
    }

    /// <inheritdoc/>
    protected override void OnEndMouseDown(MouseCallbackEventArgs e)
    {
        if (filter is not null)
        {
            SelectionFilterSettings.UpdateFromState(filter);
            filter = null;
        }
        bool isShaded = false;
        if (e.View is { } shown)
        {
            PutBackMode(shown.ActiveViewport);
            isShaded = shown.ActiveViewport.DisplayMode?.DisplayAttributes.ShadingEnabled == true;
        }
        if (depth is { } whole && e.View is { } view)
        {
            ReachOnly(view.ActiveViewport, whole);
            depth = null;
            if (isShaded)
            {
                // The depths are not exactly what they were, and the next click looks at the picture again.
                view.Redraw();
            }
        }
    }

    private void PutBackMode(RhinoViewport viewport)
    {
        if (mode is not null)
        {
            viewport.DisplayMode = mode;
            mode = null;
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseCallbackEventArgs e)
    {
        if (pressed is not { } from || Look(e) is not { } look)
        {
            return;
        }
        before = Selected(look.Doc);
        if (from != e.ViewportPoint && Command.InCommand())
        {
            ReachStraight(look);
        }
    }

    /// <inheritdoc/>
    protected override void OnEndMouseUp(MouseCallbackEventArgs e)
    {
        if (pressed is not { } from || Look(e) is not { } look)
        {
            return;
        }
        pressed = null;
        Point to = e.ViewportPoint;
        if (from == to)
        {
            return;
        }
        if (!Command.InCommand())
        {
            Correct(look, from, to);
            return;
        }
        // A command looks at the rectangle after this, and nothing can be taken out of its list any more.
        (double Near, double Far)? whole = depth;
        depth = null;
        Eto.Forms.Application.Instance.AsyncInvoke(() =>
        {
            if (whole is { } back)
            {
                ReachOnly(look.Viewport, back);
            }
            int hidden = Wrong(look, from, to).Length;
            if (hidden > 0)
            {
                RhinoApp.WriteLine(hidden == 1 ? "1 object that this view hides is selected too." : $"{hidden} objects that this view hides are selected too.");
            }
        });
    }

    /// <summary>
    /// For a rectangle during a command: let the view reach only as deep as it shows things. That works for limits that the
    /// view looks straight at: heights from above, and a section that it is aligned with. Others are no depths.
    /// </summary>
    private void ReachStraight(Sight look)
    {
        Vector3d way = look.Viewport.CameraDirection;
        way.Unitize();
        if (!look.Viewport.IsParallelProjection || look.Pieces.Length == 0)
        {
            return;
        }
        (double near, double far) = DepthOf(look.Viewport);
        depth = (near, far);
        foreach (Limit limit in SeenSpace.Around(look.Pieces).Where(l => Math.Abs(l.Keeps * way) > 1 - 1e-9))
        {
            double at = way * (limit.Point - look.Viewport.CameraLocation);
            (near, far) = limit.Keeps * way > 0 ? (Math.Max(near, at), far) : (near, Math.Min(far, at));
        }
        if (near < far)
        {
            ReachOnly(look.Viewport, (near, far));
        }
    }

    private sealed record Sight(RhinoDoc Doc, RhinoView View, RhinoViewport Viewport, Piece[] Pieces);

    /// <summary>The view under the mouse, when it hides something and objects can be picked now.</summary>
    private static Sight? Look(MouseCallbackEventArgs e) =>
        e.MouseButton == MouseButton.Left && e.View is { Document: { } doc } view && (!Command.InCommand() || RhinoGet.InGetObject(doc))
        && (SeenSpace.In(doc, view.ActiveViewport)
            // A view that shows all of the model can still leave out parts of objects. Then it is one piece without limits.
            ?? (PlanOnlyParts.LeavesOut(doc, view.ActiveViewport) ? [new Piece([])] : null)) is { } pieces
            ? new(doc, view, view.ActiveViewport, pieces) : null;

    /// <summary>
    /// Let the view reach only the nearest visible heights under the cursor with something to pick. Behind one pixel,
    /// visible and hidden heights follow one another, so each is a range of depths.
    /// </summary>
    /// <returns>Whether Rhino can pick now. Otherwise it would find something hidden.</returns>
    private bool Reach(Sight look, MouseCallbackEventArgs e)
    {
        bool isReady = false;
        FaceHit? face = faces.FirstOrDefault(f => f.IsSeen);
        double end = face is null ? double.MaxValue : DepthOf(look, e.ViewportPoint, face);
        foreach ((double near, double most) in Ranges(look, e.ViewportPoint).Where(r => r.Near < end))
        {
            // What is behind a face that can be seen cannot be seen.
            double far = Math.Min(most, end);
            ReachOnly(look.Viewport, (near, far));
            Found found = Find(look, e.ViewportPoint);
            isReady = !found.HasHidden;
            if (found.Visible.Length == 0)
            {
                continue;
            }
            if (isReady || ReachLess(look, e.ViewportPoint, near, far))
            {
                return true;
            }
            // The edge of something hidden is in the same place, as with walls above each other.
            if (!Command.InCommand())
            {
                e.Cancel = true;
                Select(look.Doc, found.Visible[0], e.ShiftKeyDown, e.IsCtrlDown());
                return true;
            }
        }
        if (face is null)
        {
            return isReady;
        }
        Take(look, e, face.Item);
        return true;
    }

    /// <summary>Take the object whose face can be seen, when no edge is in front of it. Rhino would find the hidden face.</summary>
    private static void Take(Sight look, MouseCallbackEventArgs e, RhinoObject item)
    {
        e.Cancel = true;
        if (Command.InCommand())
        {
            // Nothing else adds to the list of a command that asks for objects.
            RhinoApp.SendKeystrokes($"_SelID {item.Id}", true);
        }
        else
        {
            Select(look.Doc, item, e.ShiftKeyDown, e.IsCtrlDown());
        }
    }

    /// <summary>How deep the view has to reach for a face at a pixel, with its edges that are near enough to be picked.</summary>
    private static double DepthOf(Sight look, Point at, FaceHit face)
    {
        Ray ray = RayAt(look.Viewport, at.X, at.Y)!;
        Point3d place = ray.Line.PointAt(face.At);
        look.Viewport.GetDepth(place, out double deep);
        look.Viewport.GetWorldToScreenScale(place, out double pixels);
        return deep + (2 * ModelAidSettings.MousePickboxRadius / pixels);
    }

    /// <summary>Whether the view shows faces. Technical does, though Rhino does not count it as shaded.</summary>
    private static bool IsShaded(Sight look) => look.Viewport.DisplayMode is { } shown
        && (shown.DisplayAttributes.ShadingEnabled || shown.Id == DisplayModeDescription.TechId);

    /// <summary>Whether something hidden is selected here. Rhino would drag it.</summary>
    private static bool IsOnHiddenSelection(Sight look, Point at)
    {
        using PickContext pick = At(look, at);
        return look.Doc.Objects.GetSelectedObjects(true, true)
            .Any(o => pick.PickFrustumTest(o.Geometry.GetBoundingBox(true), out _) && SeenSpace.Of(o, look.Viewport, look.Pieces).Length == 0);
    }

    /// <summary>Stay further from the hidden heights, until only visible objects are left.</summary>
    private bool ReachLess(Sight look, Point at, double near, double far)
    {
        look.Viewport.GetWorldToScreenScale(OnAxis(look.Viewport, (near + far) / 2), out double pixels);
        for (double less = ModelAidSettings.MousePickboxRadius / pixels; less < (far - near) / 2; less *= 3)
        {
            ReachOnly(look.Viewport, (near + less, far - less));
            Found left = Find(look, at);
            if (!left.HasHidden)
            {
                return left.Visible.Length > 0;
            }
        }
        return false;
    }

    /// <summary>
    /// The visible heights under a pixel as depths, from near to far. Rhino also finds what is a few pixels away, so this
    /// looks as far above and below the pixel.
    /// </summary>
    private static IEnumerable<(double Near, double Far)> Ranges(Sight look, Point at)
    {
        int radius = ModelAidSettings.MousePickboxRadius;
        Ray[] rays = [.. new[] { 0, -radius, radius }.Select(y => RayAt(look.Viewport, at.X, at.Y + y)).OfType<Ray>()];
        List<(double Near, double Far)> ranges = [];
        foreach (Piece piece in look.Pieces)
        {
            (double Near, double Far)[] parts = [.. rays.Select(r => r.In(piece)).OfType<(double, double)>()];
            if (parts.Length > 0)
            {
                ranges.Add((parts.Min(p => p.Near), parts.Max(p => p.Far)));
            }
        }
        return ranges.OrderBy(r => r.Near);
    }

    private static Ray? RayAt(RhinoViewport viewport, int x, int y)
    {
        if (!viewport.GetFrustumLine(x, y, out Line line))
        {
            return null;
        }
        viewport.GetDepth(line.From, out double start);
        viewport.GetDepth(line.To, out double end);
        return start < end ? new(line, start, end) : new(new Line(line.To, line.From), end, start);
    }

    /// <summary>The line behind a pixel through all that the view reaches, with the depths of its ends.</summary>
    private sealed record Ray(Line Line, double Start, double End)
    {
        /// <summary>The depths where it is in a piece that can be seen.</summary>
        public (double, double)? In(Piece piece)
        {
            if (piece.Along(Line) is not { } part || part.From >= part.To)
            {
                return null;
            }
            // What lies exactly on the border counts.
            double more = Border * (End - Start);
            return (Start + (part.From * (End - Start)) - more, Start + (part.To * (End - Start)) + more);
        }
    }

    private static (double Near, double Far) DepthOf(RhinoViewport viewport)
    {
        viewport.GetFrustumNearPlane(out Plane near);
        viewport.GetFrustumFarPlane(out Plane far);
        viewport.GetDepth(near.Origin, out double first);
        viewport.GetDepth(far.Origin, out double last);
        return (first, last);
    }

    private static Point3d OnAxis(RhinoViewport viewport, double depth)
    {
        Vector3d way = viewport.CameraDirection;
        way.Unitize();
        return viewport.CameraLocation + (way * depth);
    }

    private static void ReachOnly(RhinoViewport viewport, (double Near, double Far) range)
    {
        Vector3d way = viewport.CameraDirection;
        way.Unitize();
        // A box that is only long in one direction is exactly as deep as it should be, also in a slanted view.
        Vector3d along = Math.Abs(way.X) > Math.Max(Math.Abs(way.Y), Math.Abs(way.Z)) ? Vector3d.XAxis / way.X
            : Math.Abs(way.Y) > Math.Abs(way.Z) ? Vector3d.YAxis / way.Y
            : Vector3d.ZAxis / way.Z;
        (double near, double far) = range;
        // Rhino leaves some room around the box, so take that off again.
        for (int i = 0; i < 4; i++)
        {
            double half = Math.Max(far - near, Thinnest * Math.Abs(far)) / 2;
            Point3d middle = OnAxis(viewport, (near + far) / 2);
            viewport.SetClippingPlanes(new BoundingBox([middle - (along * half), middle + (along * half)]));
            (double first, double last) = DepthOf(viewport);
            (near, far) = (near + range.Near - first, far + range.Far - last);
            if (near >= far)
            {
                return;
            }
        }
    }

    private sealed record Found(RhinoObject[] Visible, bool HasHidden);

    /// <summary>
    /// The object whose cut face has its edge here, in a live section. Rhino does not know that edge. One that is selected
    /// already is left to Rhino, so that it can be dragged where Rhino does find it.
    /// </summary>
    private static RhinoObject? OnCut(Sight look, Point at)
    {
        if (SectionViews.Live(look.Doc, look.Viewport) is null)
        {
            return null;
        }
        using PickContext pick = At(look, at);
        ObjectEnumeratorSettings shown = new() { HiddenObjects = false, LockedObjects = false, ViewportFilter = look.Viewport };
        return look.Doc.Objects.GetObjectList(shown).FirstOrDefault(item => item.IsSelectable() && item.IsSelected(false) == 0
            && SeenSpace.Of(item, look.Viewport, look.Pieces) is { Length: > 0 } pieces && VisiblePart.TouchesCut(item, pieces, pick));
    }

    /// <summary>What is above the cut of a floor plan and has a line here, such as a beam or a high window with a cut of its own. Rhino does not know that line, and hides the object itself.</summary>
    private RhinoObject? OnLineAbove(Sight look, Point at)
    {
        if (!LevelViews.IsPlan(look.Viewport) || LevelViews.Cut(look.Doc, look.Viewport) is not { } level || Models.Find(look.Doc) is not { } model)
        {
            return null;
        }
        lines.Find(model, level);
        Point3d place = new(at.X, at.Y, 0);
        Point3d OnScreen(Point3d p)
        {
            Point2d pixel = look.Viewport.WorldToClient(p);
            return new(pixel.X, pixel.Y, 0);
        }
        bool IsHere(Point3d[] line) => line.Zip(line.Skip(1))
            .Any(l => new Line(OnScreen(l.First), OnScreen(l.Second)).DistanceTo(place, true) <= ModelAidSettings.MousePickboxRadius);
        return lines.AllAbove(level).Where(b => b.Lines.Any(IsHere)).Select(b => model.Block(b.Id)).OfType<RhinoObject>()
            .FirstOrDefault(b => b.IsSelectable(true, false, false, false) && Joints.IsVisible(b, look.Viewport));
    }

    private static PickContext At(Sight look, Point at)
    {
        PickContext pick = new()
        {
            View = look.View,
            PickStyle = PickStyle.PointPick,
            PickMode = PickMode.Wireframe,
            PickGroupsEnabled = false,
        };
        pick.SetPickTransform(look.Viewport.GetPickTransform(at));
        look.Viewport.GetFrustumLine(at.X, at.Y, out Line line);
        pick.PickLine = line;
        pick.UpdateClippingPlanes();
        return pick;
    }

    /// <summary>
    /// What Rhino would find at a pixel with the view as it is now. Its clicks only look at edges, also in a shaded view. Of an
    /// object that shows in part, the edge can be a hidden one.
    /// </summary>
    private Found Find(Sight look, Point at)
    {
        using PickContext pick = At(look, at);
        // In a shaded view on the screen Rhino finds faces too.
        Guid? face = faces.FirstOrDefault(f => f.IsSeen)?.Item.Id;
        ILookup<bool, RhinoObject> found = (look.Doc.Objects.PickObjects(pick) ?? []).Select(p => p.Object()).OfType<RhinoObject>()
            .DistinctBy(o => o.Id).ToLookup(IsHere);
        bool IsHere(RhinoObject item)
        {
            Piece[] parts = SeenSpace.Of(item, look.Viewport, look.Pieces);
            return (!PlanOnlyParts.LeavesOut(item, look.Viewport) && parts.Any(p => p.Fits(item))) || (parts.Length > 0 && VisiblePart.Touches(item, parts, pick)) || item.Id == face;
        }
        // That leaves out what is selected already, which can be dragged or taken away. Their boxes are near enough.
        IEnumerable<RhinoObject> selected = look.Doc.Objects.GetSelectedObjects(true, true)
            .Where(o => SeenSpace.Of(o, look.Viewport, look.Pieces).Length > 0 && pick.PickFrustumTest(o.Geometry.GetBoundingBox(true), out _));
        return new([.. found[true], .. selected], found[false].Any());
    }

    /// <summary>Select an object as a click does: with its group, and Shift adds and Ctrl takes away.</summary>
    private static void Select(RhinoDoc doc, RhinoObject item, bool adds, bool removes)
    {
        if (!adds && !removes)
        {
            doc.Objects.UnselectAll();
        }
        foreach (RhinoObject one in (item.GetGroupList() ?? []).SelectMany(doc.Objects.FindByGroup).Append(item))
        {
            one.Select(!removes);
        }
        doc.Views.Redraw();
    }

    private static HashSet<Guid> Selected(RhinoDoc doc) => [.. doc.Objects.GetSelectedObjects(true, true).Select(o => o.Id)];

    /// <summary>Take back what a rectangle did to objects that cannot be seen in it.</summary>
    private void Correct(Sight look, Point from, Point to)
    {
        RhinoObject[] wrong = Wrong(look, from, to);
        foreach (RhinoObject item in wrong)
        {
            item.Select(before.Contains(item.Id));
        }
        if (wrong.Length > 0)
        {
            look.Doc.Views.Redraw();
        }
    }

    /// <summary>What a rectangle selected, or took out of the selection, and cannot be seen in it.</summary>
    private RhinoObject[] Wrong(Sight look, Point from, Point to)
    {
        HashSet<Guid> after = Selected(look.Doc);
        RhinoObject[] changed = [.. before.Except(after).Concat(after.Except(before)).Select(look.Doc.Objects.FindId).OfType<RhinoObject>()];
        if (changed.Length == 0)
        {
            return [];
        }
        bool crosses = GeneralSettings.MouseSelectMode switch
        {
            MouseSelectMode.Crossing => true,
            MouseSelectMode.Window => false,
            _ => to.X < from.X,
        };
        using PickContext pick = new() { View = look.View, PickStyle = PickStyle.CrossingPick, PickMode = PickMode.Wireframe };
        pick.SetPickTransform(look.Viewport.GetPickTransform(Rectangle.FromLTRB(
            Math.Min(from.X, to.X), Math.Min(from.Y, to.Y), Math.Max(from.X, to.X), Math.Max(from.Y, to.Y))));
        pick.UpdateClippingPlanes();
        // A crossing that is all inside a face touches no edge.
        Line[] inside = !IsShaded(look) ? [] : [.. Enumerable.Range(0, 25)
            .Select(i => RayAt(look.Viewport, from.X + ((to.X - from.X) * (i % 5) / 4), from.Y + ((to.Y - from.Y) * (i / 5) / 4))).OfType<Ray>().Select(r => r.Line)];
        bool IsRight(RhinoObject item)
        {
            Piece[] parts = SeenSpace.Of(item, look.Viewport, look.Pieces);
            return parts.Length > 0
                && (!crosses || (!PlanOnlyParts.LeavesOut(item, look.Viewport) && parts.Any(p => p.Fits(item))) || VisiblePart.Touches(item, parts, pick) || inside.Any(l => FaceUnder.IsSeen(item, look.Viewport, parts, l)));
        }
        ILookup<bool, RhinoObject> sorted = changed.ToLookup(IsRight);
        // Objects of a group go together.
        HashSet<int> groups = [.. sorted[true].SelectMany(o => o.GetGroupList() ?? [])];
        return [.. sorted[false].Where(o => !(o.GetGroupList() ?? []).Any(groups.Contains))];
    }
}
