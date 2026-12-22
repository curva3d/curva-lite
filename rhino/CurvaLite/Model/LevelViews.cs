using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Which level each view works on, which cut it has and which levels it hides. These are texts of the viewport, which
/// Rhino saves with it in the file. They name the level, so they follow when its height changes.
/// </summary>
internal static class LevelViews
{
    private const string CurrentKey = "CurvaLiteLevel", CutKey = "CurvaLiteCut", HiddenKey = "CurvaLiteHidden", EnvironmentKey = "CurvaLiteEnvironment", CeilingKey = "CurvaLiteCeiling";

    /// <summary>The last answer for each view, as this is asked each time it is drawn.</summary>
    private static readonly Dictionary<Guid, (FileLevels Levels, string? Hidden, string? CutText, bool IsOutsideHidden, Band[]? Bands, SeenPiece[]? Pieces)> Answers = [];

    /// <summary>How many answers are kept, for tests.</summary>
    internal static int Kept => Answers.Count;

    /// <summary>A document closed, and its views with it. What other views show is worked out again.</summary>
    public static void Forget() => Answers.Clear();

    /// <summary>The level whose cut plane a view has, or null.</summary>
    public static LevelPlace? Cut(RhinoDoc doc, RhinoViewport view) =>
        Named(view, CutKey) is { } level ? LevelStore.Find(doc)?.Place(level) : null;

    /// <summary>Cut a view at the cut plane of a level. Null turns the cut off.</summary>
    public static void SetCut(RhinoViewport view, Guid? level)
    {
        view.SetUserString(CutKey, level?.ToString());
        if (level is null)
        {
            // Without a cut it is a plain view again, with the plain name.
            view.SetUserString(CeilingKey, null);
            view.Name = view.Name switch { var n when n.StartsWith("Top - ") => "Top", var n when n.StartsWith("Ceiling - ") => "Top Reflected", var n => n };
        }
    }

    /// <summary>
    /// The current level of a view: the one that its construction plane is at, and never a hidden one. Where levels of several
    /// buildings are at that height, it is the one that the user chose.
    /// </summary>
    public static LevelPlace? Current(RhinoDoc doc, RhinoViewport view)
    {
        double z = view.ConstructionPlane().OriginZ;
        double unit = Units.Of(doc).Scale;
        LevelPlace[] here = [.. LevelStore.Find(doc)?.Places.Where(p => IsSame(p.Z * unit, z) && !IsHidden(view, p.Id)) ?? []];
        Guid? chosen = Named(view, CurrentKey);
        return Array.Find(here, p => p.Id == chosen) ?? here.FirstOrDefault();
    }

    /// <summary>Whether a view hides a level.</summary>
    public static bool IsHidden(RhinoViewport view, Guid level) => Array.IndexOf(Hidden(view), level) >= 0;

    /// <summary>What a view hides, as it is saved with it.</summary>
    public static string? HiddenText(RhinoViewport view) => view.GetUserString(HiddenKey) is { Length: > 0 } text ? text : null;

    /// <summary>
    /// The heights that a view shows, from low to high and in the file's unit. Null when it hides nothing and has no cut.
    /// </summary>
    public static Band[]? Bands(RhinoDoc doc, RhinoViewport view) => Look(doc, view).Bands;

    /// <summary>
    /// What a view shows place by place, when a boundary of a building makes that differ from one place to another.
    /// Null when the heights say all.
    /// </summary>
    public static SeenPiece[]? Pieces(RhinoDoc doc, RhinoViewport view) => Look(doc, view).Pieces;

    /// <summary>Whether a view hides the area around the buildings.</summary>
    public static bool IsOutsideHidden(RhinoViewport view) => view.GetUserString(EnvironmentKey) == "hidden";

    internal static (Band[]? Bands, SeenPiece[]? Pieces) Look(RhinoDoc doc, RhinoViewport view)
    {
        // The texts are compared as they are, so that nothing is parsed while they stay the same.
        bool isCeiling = IsCeiling(view);
        (string? hidden, string? cutText, bool isOutside) = (HiddenText(view), view.GetUserString(CutKey) + (isCeiling ? "+" : ""), IsOutsideHidden(view));
        Guid? cut = null;
        if ((hidden is null && string.IsNullOrEmpty(cutText?.TrimEnd('+')) && !isOutside) || LevelStore.Find(doc) is not { } levels)
        {
            return (null, null);
        }
        if (Answers.TryGetValue(view.Id, out var last) && ReferenceEquals(last.Levels, levels) && last.Hidden == hidden
            && last.CutText == cutText && last.IsOutsideHidden == isOutside)
        {
            return (last.Bands, last.Pieces);
        }
        cut = Named(view, CutKey);
        double unit = Units.Of(doc).Scale;
        SeenLevels seen = CoreSession.LevelView(levels.List, new LevelView(Hidden(view), null, cut, isOutside, isCeiling), null);
        Band[]? bands = [.. seen.Bands.Select(b => new Band(b.Low * unit, b.High * unit))];
        bands = bands is [{ Low: null, High: null }] ? null : bands;
        SeenPiece[]? pieces = seen.Pieces is { } list && list.Any(p => p.Sides.Length > 0)
            ? [.. list.Select(p => new SeenPiece(
                p.Low * unit, p.High * unit,
                [.. p.Sides.Select(s => new SeenSide([s.Point[0] * unit, s.Point[1] * unit], s.Keeps))]))]
            : null;
        Answers[view.Id] = (levels, hidden, cutText, isOutside, bands, pieces);
        return (bands, pieces);
    }

    /// <summary>The same for the active view, in metres: what a command can choose from.</summary>
    public static Band[]? Seen(RhinoDoc doc)
    {
        double unit = Units.Of(doc).Scale;
        return doc.Views.ActiveView is { } view ? Bands(doc, view.ActiveViewport)?.Select(b => new Band(b.Low / unit, b.High / unit)).ToArray() : null;
    }

    /// <summary>Change what a view shows of the levels.</summary>
    /// <exception cref="CoreException">The level is not in the list.</exception>
    public static void Edit(RhinoDoc doc, RhinoViewport view, JsonObject edit)
    {
        LevelView before = new(Hidden(view), Current(doc, view)?.Id, Named(view, CutKey), IsOutsideHidden(view), IsCeiling(view));
        FileLevels levels = LevelStore.Of(doc);
        LevelView after = CoreSession.LevelView(levels.List, before, edit).View;
        view.SetUserString(HiddenKey, after.Hidden.Length > 0 ? string.Join(",", after.Hidden) : null);
        SetCut(view, after.Cut);
        view.SetUserString(EnvironmentKey, after.EnvironmentHidden ? "hidden" : null);
        Spread(doc, view);
        bool isChosen = edit["id"]?.GetValue<string>() == after.Current?.ToString();
        if (after.Current != before.Current || isChosen)
        {
            view.SetUserString(CurrentKey, after.Current?.ToString());
            if (levels.Place(after.Current) is { } level)
            {
                MoveTo(view, level.Z * Units.Of(doc).Scale);
            }
        }
    }

    /// <summary>Make a level the current one, and show it and the levels above it in its building.</summary>
    public static void MakeCurrent(RhinoDoc doc, RhinoViewport view, LevelPlace level) =>
        Edit(doc, view, ViewEdits.MakeCurrent(level.Id));

    /// <summary>Put the construction plane of a view on a level. What the view shows stays as it is.</summary>
    public static void SetPlane(RhinoDoc doc, RhinoViewport view, LevelPlace level)
    {
        // Of two levels at one height, the one asked for is the current one afterwards.
        view.SetUserString(CurrentKey, level.Id.ToString());
        MoveTo(view, level.Z * Units.Of(doc).Scale);
    }

    /// <summary>Turn a view into a floor plan. Its construction plane keeps its height, so its level stays current.</summary>
    public static void MakePlan(RhinoDoc doc, RhinoViewport view, LevelPlace level)
    {
        // Set floor plan: from above, cut, hidden-line display, zoomed to the building.
        MakePlan(doc, view, level, false, true);
    }

    /// <summary>Whether a view looks straight down, so that it can show a floor plan.</summary>
    public static bool IsPlan(RhinoViewport view) =>
        view.IsParallelProjection && view.CameraDirection.IsParallelTo(-Vector3d.ZAxis) == 1;

    /// <summary>
    /// Keep the construction planes of views on their level when it moves. Rhino also leaves them where they are when it
    /// scales the model to another unit.
    /// </summary>
    /// <param name="doc">The document.</param>
    /// <param name="before">The levels as they were, and how many of the file's units were in a metre.</param>
    /// <param name="after">The same for now.</param>
    public static void Follow(RhinoDoc doc, (FileLevels Levels, double Unit) before, (FileLevels Levels, double Unit) after)
    {
        foreach (RhinoViewport view in doc.Views.Select(v => v.ActiveViewport))
        {
            Guid? level = Named(view, CurrentKey);
            if (before.Levels.Place(level) is not { } old || after.Levels.Place(level) is not { } now)
            {
                continue;
            }
            (double from, double to) = (old.Z * before.Unit, now.Z * after.Unit);
            if (from != to && IsSame(view.ConstructionPlane().OriginZ, from))
            {
                MoveTo(view, to);
            }
        }
    }

    /// <summary>Whether a view looks up at a ceiling: a reflected ceiling plan. What its cut keeps is what is above it.</summary>
    public static bool IsCeiling(RhinoViewport view) => view.GetUserString(CeilingKey) == "yes";

    /// <summary>
    /// A floor plan or a ceiling plan of a level in a view. Aligning turns the view from above (or from below as in a mirror) and cuts
    /// it, and nothing else changes. Setting also takes the hidden-line display, zooms to the outline of the building, and turns the
    /// live section off.
    /// </summary>
    public static void MakePlan(RhinoDoc doc, RhinoViewport view, LevelPlace level, bool isCeiling, bool isSet)
    {
        double z = view.ConstructionPlane().OriginZ;
        string name = LevelStore.Of(doc).List.Buildings.SelectMany(b => b.Levels).FirstOrDefault(l => l.Id == level.Id)?.Name ?? "";
        view.SetProjection(DefinedViewportProjection.Top, "Top", true);
        if (isCeiling && !view.ChangeToParallelReflectedProjection())
        {
            // Where Rhino will not, look up from below with the up of the screen as before, which is the same picture.
            Point3d at = view.CameraTarget;
            view.SetCameraLocations(at, new Point3d(at.X, at.Y, at.Z - 100));
            view.CameraUp = Vector3d.YAxis;
        }
        view.Name = name.Length == 0 ? (isCeiling ? "Ceiling" : "Top") : $"{(isCeiling ? "Ceiling" : "Top")} - {name}";
        view.SetUserString(CeilingKey, isCeiling ? "yes" : null);
        MoveTo(view, z);
        view.SetUserString(CutKey, level.Id.ToString());
        if (!isSet)
        {
            return;
        }
        HideLines(view);
        Zoom(doc, view, level);
    }

    /// <summary>Show a view with hidden lines, as the Set buttons of VisualARQ do.</summary>
    internal static void HideLines(RhinoViewport view)
    {
        // By the English name, as the local name depends on the language of Rhino. Without a mode of that name, Technical.
        DisplayModeDescription[] modes = DisplayModeDescription.GetDisplayModes();
        if ((modes.FirstOrDefault(m => m.EnglishName == "Hidden") ?? modes.FirstOrDefault(m => m.EnglishName == "Technical")) is { } hidden)
        {
            view.DisplayMode = hidden;
        }
    }

    /// <summary>Zoom to the outline of the building of a level, or to all objects when it has none.</summary>
    private static void Zoom(RhinoDoc doc, RhinoViewport view, LevelPlace level)
    {
        Building? building = LevelStore.Of(doc).List.Buildings.FirstOrDefault(b => b.Levels.Any(l => l.Id == level.Id));
        if (building?.Boundary is { Length: > 2 } corners)
        {
            double unit = Units.Of(doc).Scale;
            BoundingBox box = new(corners.Select(c => new Point3d(c[0] * unit, c[1] * unit, view.ConstructionPlane().OriginZ)));
            view.ZoomBoundingBox(box);
        }
        else
        {
            view.ZoomExtents();
        }
    }

    /// <summary>The model views that have no ceiling plan, that follow the active one when the switch for all views is on.</summary>
    private static IEnumerable<RhinoViewport> Others(RhinoDoc doc, RhinoViewport from) =>
        doc.Views.Select(v => v.ActiveViewport).Where(v => v.Id != from.Id && !IsCeiling(v));

    /// <summary>
    /// With the switch for all views on, give the other model views what this one hides, and its cut. A view that has a cut of
    /// its own, such as a floor plan view of another level, keeps it: description 44 (the same levels in all views) says that
    /// turning the cut on in one view turned it on in all four, and that turning it off changed nothing, so only a view without a
    /// cut gets one, and a view never loses its own.
    /// </summary>
    public static void Spread(RhinoDoc doc, RhinoViewport from)
    {
        if (!LevelStates.IsForAllViews(doc) || IsCeiling(from))
        {
            return;
        }
        foreach (RhinoViewport view in Others(doc, from))
        {
            view.SetUserString(HiddenKey, from.GetUserString(HiddenKey));
            view.SetUserString(EnvironmentKey, from.GetUserString(EnvironmentKey));
            if (from.GetUserString(CutKey) is { } cut && view.GetUserString(CutKey) is null)
            {
                view.SetUserString(CutKey, cut);
            }
            view.SetUserString(ReferencePlans.Key, from.GetUserString(ReferencePlans.Key));
        }
    }

    /// <summary>What a view hides, and whether it hides the surroundings, to keep in a level state.</summary>
    public static (Guid[] Hidden, bool IsOutsideHidden) Seen(RhinoViewport view) => (Hidden(view), IsOutsideHidden(view));

    /// <summary>Give a view what a level state has. A level that is gone is left out, and one that is new shows. The cut and the current level stay.</summary>
    public static void Load(RhinoDoc doc, RhinoViewport view, LevelState state)
    {
        HashSet<Guid> there = [.. LevelStore.Of(doc).List.Buildings.SelectMany(b => b.Levels).Select(l => l.Id)];
        Guid[] hidden = [.. state.Hidden.Where(there.Contains)];
        view.SetUserString(HiddenKey, hidden.Length > 0 ? string.Join(",", hidden) : null);
        view.SetUserString(EnvironmentKey, state.IsOutsideHidden ? "hidden" : null);
        Spread(doc, view);
    }

    private static Guid[] Hidden(RhinoViewport view) =>
        [.. (HiddenText(view) ?? "").Split(',').Select(t => Guid.TryParse(t, out Guid id) ? id : Guid.Empty).Where(id => id != Guid.Empty)];

    private static Guid? Named(RhinoViewport view, string key) => Guid.TryParse(view.GetUserString(key), out Guid id) ? id : null;

    /// <summary>
    /// Whether two heights are the same, allowing for rounding. They are in the file's unit, as another unit can make
    /// the real sizes very small or large.
    /// </summary>
    internal static bool IsSame(double a, double b) => Math.Abs(a - b) <= 1e-6 + (1e-9 * Math.Abs(a));

    private static void MoveTo(RhinoViewport view, double z)
    {
        ConstructionPlane place = view.GetConstructionPlane();
        Plane plane = place.Plane;
        plane.OriginZ = z;
        place.Plane = plane;
        view.SetConstructionPlane(place);
    }
}
