using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// What the levels panel and the command line both do to the list of levels. Each one is one change of the list, so one
/// undo step. Lengths that come in are in the file's unit, and go out in metres.
/// </summary>
internal static class LevelActions
{
    /// <summary>The panel sets this before it runs the boundary command, so that the command knows the building.</summary>
    internal static Guid? PendingBuilding { get; set; }

    /// <summary>Several levels at once, or sub-levels of a level. Without values the starting ones are used.</summary>
    public static void AddLevels(RhinoDoc doc, AddLevelsWindowValues values) => LevelStore.Edit(doc, LevelEdits.AddLevels(values.WithIds()));

    /// <summary>A copy of a level with its sub-levels, at the same elevation.</summary>
    public static Guid DuplicateLevel(RhinoDoc doc, Guid level)
    {
        (Building building, _) = Find(doc, level);
        Guid copy = Guid.NewGuid();
        // One id for each level inside it.
        Guid[] inside = [.. Enumerable.Range(0, Inside(building, level).Count()).Select(_ => Guid.NewGuid())];
        LevelStore.Edit(doc, LevelEdits.DuplicateLevel(level, [copy, .. inside]));
        return copy;
    }

    /// <summary>A copy of a building with all its levels.</summary>
    public static Guid DuplicateBuilding(RhinoDoc doc, Guid building)
    {
        Building found = LevelStore.Of(doc).List.Buildings.First(b => b.Id == building);
        Guid copy = Guid.NewGuid();
        LevelStore.Edit(doc, LevelEdits.DuplicateBuilding(building, [copy, .. found.Levels.Select(_ => Guid.NewGuid())]));
        return copy;
    }

    /// <summary>A sub-level inside a level or another sub-level.</summary>
    public static Guid AddSubLevel(RhinoDoc doc, Guid parent)
    {
        Guid id = Guid.NewGuid();
        LevelStore.Edit(doc, LevelEdits.AddSubLevel(id, parent));
        return id;
    }

    /// <summary>The outline of a building from corners in the file's unit, or none.</summary>
    public static void SetBoundary(RhinoDoc doc, Guid building, IEnumerable<Point3d>? corners)
    {
        double scale = Units.Of(doc).Scale;
        LevelStore.Edit(doc, LevelEdits.SetBoundary(building, corners?.Select(p => new[] { p.X / scale, p.Y / scale })));
    }

    /// <summary>The outline of a building as a rectangle between two corners.</summary>
    public static void SetRectangle(RhinoDoc doc, Guid building, Point3d a, Point3d b) => SetBoundary(doc, building,
        [new Point3d(a.X, a.Y, 0), new Point3d(b.X, a.Y, 0), new Point3d(b.X, b.Y, 0), new Point3d(a.X, b.Y, 0)]);

    /// <summary>The outline of a building from a closed curve made of straight lines.</summary>
    /// <exception cref="CoreException">The curve is not closed or has curved parts.</exception>
    public static void SetFromCurve(RhinoDoc doc, Guid building, Curve curve)
    {
        if (!curve.IsClosed || !curve.TryGetPolyline(out Polyline line))
        {
            throw new CoreException("A boundary comes from a closed curve with straight sides.");
        }
        SetBoundary(doc, building, line.Take(line.Count - 1));
    }

    /// <summary>The outline of a building as a closed polyline in the model, at the height of its lowest level.</summary>
    /// <returns>The object, or null when the building has no boundary.</returns>
    public static Guid? ExtractBoundary(RhinoDoc doc, Guid building)
    {
        FileLevels levels = LevelStore.Of(doc);
        Building found = levels.List.Buildings.First(b => b.Id == building);
        if (found.Boundary is not { Length: > 2 } corners)
        {
            return null;
        }
        double scale = Units.Of(doc).Scale;
        double z = (found.Levels.Length > 0 ? levels.Place(found.Levels[0].Id)?.Z ?? 0 : 0) * scale;
        Polyline line = new([.. corners.Select(c => new Point3d(c[0] * scale, c[1] * scale, z)), new Point3d(corners[0][0] * scale, corners[0][1] * scale, z)]);
        return doc.Objects.AddPolyline(line);
    }

    /// <summary>Show or hide the area outside the boundaries in the active view.</summary>
    public static void SetOutside(RhinoDoc doc, bool isShown) =>
        LevelViews.Edit(doc, doc.Views.ActiveView!.ActiveViewport, ViewEdits.Environment(isShown));

    /// <summary>The building or level that a name or <c>Building/Level</c> tells, or null.</summary>
    public static (Building Building, Level? Level)? Named(RhinoDoc doc, string text)
    {
        string[] parts = text.Split('/', 2, StringSplitOptions.TrimEntries);
        foreach (Building building in LevelStore.Of(doc).List.Buildings)
        {
            bool isBuilding = string.Equals(building.Name, parts[0], StringComparison.CurrentCultureIgnoreCase);
            if (isBuilding && parts.Length == 1)
            {
                return (building, null);
            }
            Level? level = building.Levels.FirstOrDefault(l => string.Equals(l.Name, parts[^1], StringComparison.CurrentCultureIgnoreCase)
                && (parts.Length == 1 || isBuilding));
            if (level is not null)
            {
                return (building, level);
            }
        }
        return null;
    }

    private static (Building, Level) Find(RhinoDoc doc, Guid level)
    {
        foreach (Building building in LevelStore.Of(doc).List.Buildings)
        {
            if (building.Levels.FirstOrDefault(l => l.Id == level) is { } found)
            {
                return (building, found);
            }
        }
        throw new CoreException("This level is not in the list.");
    }

    /// <summary>The levels and sub-levels inside a level, at any depth.</summary>
    internal static Guid[] SubLevels(RhinoDoc doc, Guid level) => [.. Inside(Find(doc, level).Item1, level).Select(l => l.Id)];

    private static IEnumerable<Level> Inside(Building building, Guid level)
    {
        HashSet<Guid> ids = [level];
        bool isGrowing = true;
        while (isGrowing)
        {
            isGrowing = false;
            foreach (Level l in building.Levels.Where(l => l.Parent is { } p && ids.Contains(p) && !ids.Contains(l.Id)))
            {
                ids.Add(l.Id);
                isGrowing = true;
            }
        }
        return building.Levels.Where(l => l.Id != level && ids.Contains(l.Id));
    }
}
