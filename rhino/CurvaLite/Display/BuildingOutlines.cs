using System.Drawing;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// The outline of a building as a dotted line at its elevation, in all model views, while the building is selected in the list of
/// levels. With the switch Show outlines, those of all buildings show all the time. It is no object: it cannot be selected or
/// snapped to, and it does not print.
/// </summary>
internal sealed class BuildingOutlines : DisplayConduit
{
    private const string AllKey = "CurvaLiteShowOutlines";

    /// <summary>The building that is selected in the panel of levels, or none.</summary>
    public static Guid? Chosen { get; set; }

    /// <summary>Whether the outlines of all buildings show all the time. It starts on.</summary>
    public static bool ShowsAll(RhinoDoc doc) => doc.Strings.GetValue(AllKey) != "no";

    public static void ShowAll(RhinoDoc doc, bool isOn)
    {
        Models.MustBeReadable(doc);
        doc.Strings.SetString(AllKey, isOn ? "" : "no");
    }

    /// <summary>What was worked out for a document, and what it was worked out from.</summary>
    private sealed record Made(FileLevels Levels, double Unit, bool All, Guid? Chosen, Point3d[][] Lines);

    private static readonly Dictionary<uint, Made> Cached = [];

    static BuildingOutlines() => RhinoDoc.CloseDocument += (_, e) => Forget(e.Document);

    /// <summary>How many documents have lines kept, for tests.</summary>
    internal static int Kept => Cached.Count;

    /// <summary>Forget what was worked out for a document that closed.</summary>
    internal static void Forget(RhinoDoc doc)
    {
        _ = Cached.Remove(doc.RuntimeSerialNumber);
        // The building that was chosen in the panel belongs to the file that closed.
        Chosen = null;
    }

    /// <summary>The lines of the outlines that show now, in the file.s unit: the corners, closed. They are worked out again only when the levels, the unit or what shows change.</summary>
    public static IReadOnlyList<Point3d[]> Lines(RhinoDoc doc)
    {
        if (LevelStore.Find(doc) is not { } levels)
        {
            return [];
        }
        double unit = Units.Of(doc).Scale;
        bool all = ShowsAll(doc);
        if (Cached.TryGetValue(doc.RuntimeSerialNumber, out Made? made) && ReferenceEquals(made.Levels, levels) && made.Unit == unit && made.All == all && made.Chosen == Chosen)
        {
            return made.Lines;
        }
        List<Point3d[]> lines = [];
        foreach (Building building in levels.List.Buildings)
        {
            if (building.Boundary is { Length: > 2 } corners && (all || building.Id == Chosen))
            {
                Point3d[] line = [.. corners.Select(c => new Point3d(c[0] * unit, c[1] * unit, building.Elevation * unit))];
                lines.Add([.. line, line[0]]);
            }
        }
        Cached[doc.RuntimeSerialNumber] = new Made(levels, unit, all, Chosen, [.. lines]);
        return Cached[doc.RuntimeSerialNumber].Lines;
    }

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (e.Viewport.ParentView is RhinoPageView || e.RhinoDoc is not { } doc)
        {
            return;
        }
        foreach (Point3d[] line in Lines(doc))
        {
            e.Display.DrawDottedPolyline(line, Color.Gray, false);
        }
    }
}
