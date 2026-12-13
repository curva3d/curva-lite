using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Which level each view works on and which cut it has. Both are texts of the viewport, which Rhino saves with it in
/// the file. They name the level, so they follow when its height changes.
/// </summary>
internal static class LevelViews
{
    private const string CurrentKey = "CurvaLiteLevel", CutKey = "CurvaLiteCut";

    /// <summary>The level whose cut plane a view has, or null.</summary>
    public static LevelPlace? Cut(RhinoDoc doc, RhinoViewport view) =>
        Named(view, CutKey) is { } level ? LevelStore.Find(doc)?.Place(level) : null;

    /// <summary>Cut a view at the cut plane of a level. Null turns the cut off.</summary>
    public static void SetCut(RhinoViewport view, Guid? level) => view.SetUserString(CutKey, level?.ToString());

    /// <summary>
    /// The current level of a view: the one that its construction plane is at. Where levels of several buildings are
    /// at that height, it is the one that the user chose.
    /// </summary>
    public static LevelPlace? Current(RhinoDoc doc, RhinoViewport view)
    {
        double z = view.ConstructionPlane().OriginZ;
        double unit = Units.Of(doc).Scale;
        LevelPlace[] here = [.. LevelStore.Find(doc)?.Places.Where(p => IsSame(p.Z * unit, z)) ?? []];
        Guid? chosen = Named(view, CurrentKey);
        return Array.Find(here, p => p.Id == chosen) ?? here.FirstOrDefault();
    }

    public static void MakeCurrent(RhinoDoc doc, RhinoViewport view, LevelPlace level)
    {
        view.SetUserString(CurrentKey, level.Id.ToString());
        MoveTo(view, level.Z * Units.Of(doc).Scale);
    }

    /// <summary>Turn a view into a floor plan. Its construction plane keeps its height, so its level stays current.</summary>
    public static void MakePlan(RhinoDoc doc, RhinoViewport view, LevelPlace level)
    {
        double z = view.ConstructionPlane().OriginZ;
        view.SetProjection(DefinedViewportProjection.Top, "Top", true);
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

    private static Guid? Named(RhinoViewport view, string key) => Guid.TryParse(view.GetUserString(key), out Guid id) ? id : null;

    /// <summary>
    /// Whether two heights are the same, allowing for rounding. They are in the file's unit, as another unit can make
    /// the real sizes very small or large.
    /// </summary>
    private static bool IsSame(double a, double b) => Math.Abs(a - b) <= 1e-6 + (1e-9 * Math.Abs(a));

    private static void MoveTo(RhinoViewport view, double z)
    {
        ConstructionPlane place = view.GetConstructionPlane();
        Plane plane = place.Plane;
        plane.OriginZ = z;
        place.Plane = plane;
        view.SetConstructionPlane(place);
    }
}
