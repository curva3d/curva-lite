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

    /// <summary>Whether the outlines of all buildings show all the time. It starts off.</summary>
    public static bool ShowsAll(RhinoDoc doc) => doc.Strings.GetValue(AllKey) == "yes";

    public static void ShowAll(RhinoDoc doc, bool isOn) => doc.Strings.SetString(AllKey, isOn ? "yes" : "");

    /// <summary>The lines of the outlines that show now, in the file's unit: the corners, closed.</summary>
    public static IEnumerable<Point3d[]> Lines(RhinoDoc doc)
    {
        double unit = Units.Of(doc).Scale;
        bool all = ShowsAll(doc);
        foreach (Building building in LevelStore.Find(doc)?.List.Buildings ?? [])
        {
            if (building.Boundary is { Length: > 2 } corners && (all || building.Id == Chosen))
            {
                Point3d[] line = [.. corners.Select(c => new Point3d(c[0] * unit, c[1] * unit, building.Elevation * unit))];
                yield return [.. line, line[0]];
            }
        }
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
