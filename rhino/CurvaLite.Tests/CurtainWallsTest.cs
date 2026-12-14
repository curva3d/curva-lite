using CurvaLite.Core;
using CurvaLite.UI;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with curtain walls.</summary>
public abstract class CurtainWallsTest : PicturesTest
{
    protected const string Glass = "Glass", Spandrels = "Glass with spandrels";

    /// <summary>The front of a curtain wall lies this far to the right of its line, and its back as far to the left.</summary>
    protected const double Half = 0.101;

    /// <summary>A curtain wall between two points, each written as x,y or x,y,z.</summary>
    private protected Guid Curtain(string from, string to, string options = "") =>
        Make($"_-CurtainWall {options} {from} {to} _Enter", ObjectKind.CurtainWall);

    /// <summary>The boxes around the parts with this name, in the model.</summary>
    private protected static BoundingBox[] PartsOf(Guid wall, string name) => OnRhino.Get(() =>
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(wall);
        return block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == name)
            .Select(p => p.Geometry.GetBoundingBox(block.InstanceXform)).ToArray();
    });

    /// <summary>The panes, and the panels behind spandrels.</summary>
    private protected static BoundingBox[] Panels(Guid wall) => PartsOf(wall, "Panels");

    private protected static BoundingBox[] Members(Guid wall) => PartsOf(wall, "Frame members");

    /// <summary>How many columns and storeys the panes of a curtain wall along x make.</summary>
    private protected static (int Columns, int Rows) Grid(Guid wall)
    {
        BoundingBox[] panes = Panels(wall);
        return (panes.Select(p => Math.Round(p.Center.X, 4)).Distinct().Count(), panes.Select(p => Math.Round(p.Min.Z, 4)).Distinct().Count());
    }

    private protected static (double X, double Y)[] Ends(Guid wall) =>
        [.. new[] { Known(wall).WallHandles!.Start, Known(wall).WallHandles!.End }.Select(p => (Math.Round(p[0], 4) + 0.0, Math.Round(p[1], 4) + 0.0))];

    private protected static void InWindow(Action<CurtainWallsDialog, StyleDraft> use) =>
        InWindow(ObjectKind.CurtainWall, draft => new CurtainWallsDialog(Doc, draft), use);

    private protected static CurtainWallStyle StyleNamed(string name) =>
        OnRhino.Get(() => (CurtainWallStyle)StyleStore.AllOf(Doc, ObjectKind.CurtainWall).Single(s => s.Name == name));
}
