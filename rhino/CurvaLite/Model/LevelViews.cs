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

    /// <summary>Heights that are closer together than this are the same, in metres.</summary>
    private const double Same = 1e-6;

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
        double z = Height(doc, view);
        LevelPlace[] here = [.. LevelStore.Find(doc)?.Places.Where(p => Math.Abs(p.Z - z) < Same) ?? []];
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

    /// <summary>Keep the construction planes of views on their level when it moves.</summary>
    public static void Follow(RhinoDoc doc, FileLevels before, FileLevels after)
    {
        foreach (RhinoViewport view in doc.Views.Select(v => v.ActiveViewport))
        {
            Guid? level = Named(view, CurrentKey);
            if (before.Place(level) is { } old && after.Place(level) is { } now && old.Z != now.Z
                && Math.Abs(Height(doc, view) - old.Z) < Same)
            {
                MoveTo(view, now.Z * Units.Of(doc).Scale);
            }
        }
    }

    private static Guid? Named(RhinoViewport view, string key) => Guid.TryParse(view.GetUserString(key), out Guid id) ? id : null;

    private static double Height(RhinoDoc doc, RhinoViewport view) => view.ConstructionPlane().OriginZ / Units.Of(doc).Scale;

    private static void MoveTo(RhinoViewport view, double z)
    {
        ConstructionPlane place = view.GetConstructionPlane();
        Plane plane = place.Plane;
        plane.OriginZ = z;
        place.Plane = plane;
        view.SetConstructionPlane(place);
    }
}
