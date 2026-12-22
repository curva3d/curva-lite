using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Which live section each view shows. It is a text of the viewport with the id of the section line, so it follows the
/// line, and Rhino saves it with the view in the file.
/// </summary>
internal static class SectionViews
{
    private const string LiveKey = "CurvaLiteSection";

    /// <summary>The section line whose live section a view shows, or null. One that is deleted shows nothing.</summary>
    public static Tracked? Live(RhinoDoc doc, RhinoViewport view) =>
        Guid.TryParse(view.GetUserString(LiveKey), out Guid id) && Models.Find(doc)?.Get(id) is { SectionView: not null } line ? line : null;

    /// <summary>Show a live section in a view. Null turns it off.</summary>
    public static void SetLive(RhinoViewport view, Guid? section) => view.SetUserString(LiveKey, section?.ToString());

    /// <summary>What limits the live section of a view: the cut, how far it sees, and its two ends. Null without one.</summary>
    public static Limit[]? Limits(RhinoDoc doc, RhinoViewport view)
    {
        if (Live(doc, view) is not { SectionView: { } seen, Frame: { } frame })
        {
            return null;
        }
        double unit = Units.Of(doc).Scale;
        return [.. seen.Limits.Select((l, i) => new Limit(
            new Point3d(l.Point[0], l.Point[1], frame.Origin[2]) * unit, new Vector3d(l.Keeps[0], l.Keeps[1], 0), i == 0))];
    }

    /// <summary>The limits of each piece of a live section with jogs, or of the one piece. Null without a live section.</summary>
    public static Limit[][]? PieceLimits(RhinoDoc doc, RhinoViewport view)
    {
        if (Live(doc, view) is not { SectionView: { Pieces.Length: > 1 } seen, Frame: { } frame })
        {
            return Limits(doc, view) is { } one ? [one] : null;
        }
        double unit = Units.Of(doc).Scale;
        return [.. seen.Pieces.Select(piece => piece.Select((l, i) => new Limit(
            new Point3d(l.Point[0], l.Point[1], frame.Origin[2]) * unit, new Vector3d(l.Keeps[0], l.Keeps[1], 0), i == 0)).ToArray())];
    }

    /// <summary>
    /// Whether a view never shows an object of this kind: a section line, a space or a tag in a live section, a space or a tag
    /// in the floor plan of another level than its own, and a tag in a view from aside. A guide is drawn upright there
    /// instead, by <see cref="Display.UprightGuides"/>, and its style can keep it to one plane.
    /// </summary>
    public static bool Hides(RhinoObject item, RhinoViewport view)
    {
        if (item is not InstanceObject { Document: { } doc } || Models.Find(doc)?.Get(item.Id) is not { Kind: ObjectKind.Section or ObjectKind.Space or ObjectKind.Tag or ObjectKind.Guide } known)
        {
            return false;
        }
        if (known.Kind == ObjectKind.Guide)
        {
            return Live(doc, view) is not null || IsElevation(view) || known.Shows switch
            {
                "nowhere" => true,
                "current_plane" => !IsOnPlane(doc, view, known.Base),
                _ => false,
            };
        }
        return Live(doc, view) is not null || (known.Kind != ObjectKind.Section && !IsOnLevel(doc, view, known.Base))
            || (known.Kind == ObjectKind.Tag && IsElevation(view));
    }

    /// <summary>Whether a view shows the model straight from aside. What lies flat is only a line there.</summary>
    public static bool IsElevation(RhinoViewport view) => view.IsParallelProjection && Math.Abs(view.CameraZ.Z) < 1e-6;

    /// <summary>Whether a height, in metres, belongs to the level of a floor plan. In another view it always does.</summary>
    public static bool IsOnLevel(RhinoDoc doc, RhinoViewport view, double z)
    {
        const double same = 1e-6;
        return !LevelViews.IsPlan(view) || LevelViews.Cut(doc, view) is not { } level
            || (z > level.Z - same && (level.Height is not { } height || z < level.Z + height - same));
    }

    /// <summary>
    /// Whether a height, in metres, is that of the current construction plane: in a floor plan its level, and elsewhere
    /// the plane of the view.
    /// </summary>
    private static bool IsOnPlane(RhinoDoc doc, RhinoViewport view, double z) => LevelViews.IsPlan(view) && LevelViews.Cut(doc, view) is not null
        ? IsOnLevel(doc, view, z)
        : Math.Abs((view.ConstructionPlane().OriginZ / Units.Of(doc).Scale) - z) < 1e-6;

    /// <summary>Let a view look straight at a section, with the live section on.</summary>
    public static void Align(RhinoDoc doc, RhinoViewport view, Tracked section)
    {
        Scene scene = Scene.Of(doc, view, section);
        view.PushViewProjection();
        view.ChangeToParallelProjection(true);
        StandBack(doc, view, scene, scene.Box.Center);
        SetLive(view, section.Record.Id);
    }

    /// <summary>The same with hidden lines, zoomed to the width of the section and the height of the model, and without a floor plan cut.</summary>
    public static void Set(RhinoDoc doc, RhinoViewport view, Tracked section)
    {
        Align(doc, view, section);
        LevelViews.SetCut(view, null);
        LevelViews.HideLines(view);
        Scene scene = Scene.Of(doc, view, section);
        view.ZoomBoundingBox(scene.Box);
        // Zooming goes so near that the camera stands in what is cut, and Rhino picks nothing behind it.
        StandBack(doc, view, scene, view.CameraTarget);
    }

    /// <summary>Look from in front of the whole model. In a parallel view, that does not change what is how large.</summary>
    private static void StandBack(RhinoDoc doc, RhinoViewport view, Scene scene, Point3d target)
    {
        target += scene.Looks * (scene.Looks * (scene.Box.Center - target));
        view.SetCameraLocations(target, target - (scene.Looks * scene.Away));
        view.CameraUp = Vector3d.ZAxis;
        // Until Rhino draws the view again, it would look as deep as from the old place, and pick nothing here.
        BoundingBox all = doc.Objects.BoundingBox;
        all.Union(scene.Box);
        view.SetClippingPlanes(all);
    }

    /// <summary>What a view looks at: the section line as high as what can be seen of the model.</summary>
    /// <param name="Box">The section line with that height.</param>
    /// <param name="Looks">The direction to look in.</param>
    /// <param name="Away">How far from the line nothing of the model is behind the camera.</param>
    private sealed record Scene(BoundingBox Box, Vector3d Looks, double Away)
    {
        public static Scene Of(RhinoDoc doc, RhinoViewport view, Tracked section)
        {
            Units units = Units.Of(doc);
            SectionHandles line = section.SectionHandles!;
            Vector3d looks = new(section.SectionView!.Looks[0], section.SectionView.Looks[1], 0);
            BoundingBox box = new([units.Point(line.Start), units.Point(line.End)]);
            double cut = looks * (Vector3d)box.Center;
            (double low, double high, double front) = (double.MaxValue, double.MinValue, cut);
            ObjectEnumeratorSettings shown = new() { HiddenObjects = false, ViewportFilter = view };
            foreach (RhinoObject item in doc.Objects.GetObjectList(shown).Where(o => Models.Find(doc)?.Get(o.Id)?.Kind != ObjectKind.Section))
            {
                (double bottom, double top) = SeenSpace.Reach(item, Vector3d.ZAxis);
                if (double.IsFinite(bottom) && double.IsFinite(top))
                {
                    (low, high) = (Math.Min(low, bottom), Math.Max(high, top));
                    front = Math.Min(front, SeenSpace.Reach(item, looks).Low);
                }
            }
            if (low > high)
            {
                // Nothing to see yet: one storey.
                (low, high) = (box.Min.Z, box.Min.Z + (3 * units.Scale));
            }
            (box.Min, box.Max) = (new Point3d(box.Min.X, box.Min.Y, low), new Point3d(box.Max.X, box.Max.Y, high));
            return new Scene(box, looks, cut - front + box.Diagonal.Length);
        }
    }
}
