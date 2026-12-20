using System.Text.Json.Nodes;
using CurvaLite.Core;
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
    private const string CurrentKey = "CurvaLiteLevel", CutKey = "CurvaLiteCut", HiddenKey = "CurvaLiteHidden", EnvironmentKey = "CurvaLiteEnvironment";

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
    public static void SetCut(RhinoViewport view, Guid? level) => view.SetUserString(CutKey, level?.ToString());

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
        (string? hidden, string? cutText, bool isOutside) = (HiddenText(view), view.GetUserString(CutKey), IsOutsideHidden(view));
        Guid? cut = null;
        if ((hidden is null && string.IsNullOrEmpty(cutText) && !isOutside) || LevelStore.Find(doc) is not { } levels)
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
        SeenLevels seen = CoreSession.LevelView(levels.List, new LevelView(Hidden(view), null, cut, isOutside), null);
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
        LevelView before = new(Hidden(view), Current(doc, view)?.Id, Named(view, CutKey), IsOutsideHidden(view));
        FileLevels levels = LevelStore.Of(doc);
        LevelView after = CoreSession.LevelView(levels.List, before, edit).View;
        view.SetUserString(HiddenKey, after.Hidden.Length > 0 ? string.Join(",", after.Hidden) : null);
        SetCut(view, after.Cut);
        view.SetUserString(EnvironmentKey, after.EnvironmentHidden ? "hidden" : null);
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

    /// <summary>Turn a view into a floor plan. Its construction plane keeps its height, so its level stays current.</summary>
    public static void MakePlan(RhinoDoc doc, RhinoViewport view, LevelPlace level)
    {
        double z = view.ConstructionPlane().OriginZ;
        view.SetProjection(DefinedViewportProjection.Top, "Top", true);
        // As tried in VisualARQ 3.2: the view is called after its level and shows hidden lines.
        string? name = LevelStore.Of(doc).List.Buildings.SelectMany(b => b.Levels).FirstOrDefault(l => l.Id == level.Id)?.Name;
        view.Name = name is null ? "Top" : $"Top - {name}";
        if ((Rhino.Display.DisplayModeDescription.FindByName("Hidden")
            ?? Rhino.Display.DisplayModeDescription.GetDisplayModes().FirstOrDefault(m => m.EnglishName.Contains("Hidden", StringComparison.OrdinalIgnoreCase))) is { } hidden)
        {
            view.DisplayMode = hidden;
        }
        MoveTo(view, z);
        SetCut(view, level.Id);
        view.ZoomExtents();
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
