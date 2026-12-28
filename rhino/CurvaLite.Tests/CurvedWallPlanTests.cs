using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Curved walls with layers in plan: beside a straight one, as a circle, and with a door, as pictures to look at.</summary>
public sealed class CurvedWallPlanTests : WindowsTest
{
    /// <summary>The core's plan cut of a wall at the usual cut height: how many lines and arcs, or none when it has no cut.</summary>
    private static string CutOf(Guid id) => OnRhino.Get(() =>
    {
        LevelPlace level = LevelViews.Cut(Doc, View("Top").ActiveViewport)!;
        CutLines[] cut = Models.Find(Doc)!.Core.CutLines(level.CutZ, level.Z, level.Height is { } h ? level.Z + h : null);
        return cut.FirstOrDefault(c => c.Id == id) is { } found
            ? $"lines {found.Lines.Length}, arcs {found.Arcs.Length}"
            : "not in the core's cut";
    });

    private static int ArcsOf(Guid id)
    {
        string text = CutOf(id);
        return text.StartsWith("lines", StringComparison.Ordinal) ? int.Parse(text.Split("arcs ")[1]) : 0;
    }

    private void PlanView(BoundingBox box)
    {
        Show("Top", box);
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
    }

    [Test]
    public void CurvedAndStraightWithLayersInPlan()
    {
        Guid straight = Make("_-Wall _Style Outside_wall_350_mm 0,-4 4,-4 _Enter _Enter", ObjectKind.Wall);
        Guid curved = Make("_-Wall _Style Outside_wall_350_mm 0,2 4,2 _Enter _Enter", ObjectKind.Wall);
        OneAction(() => Type($"_CurveWall _SelID {curved} _Enter 2,4,0"));
        PlanView(new BoundingBox(-1, -6, 0, 5, 6, 1));
        Save("plan-straight-and-curved", "Top", "Wireframe");
        Assert.That(CutOf(straight), Does.StartWith("lines"), "the straight wall is in the plan");
        Assert.That(ArcsOf(curved), Is.GreaterThan(0), "the curved wall's layers are in the plan as arcs");
        Make("_-SectionLine 2,-6 2,8 _Enter 10,0 _Enter", ObjectKind.Section);
        Save("plan-with-section-line", "Top", "Wireframe");
    }

    [Test]
    public void ACircleIsTwoCurvedWallsWithLayersInPlan()
    {
        Guid circle = OnRhino.Get(() => Doc.Objects.AddCurve(new ArcCurve(new Circle(new Point3d(20, 0, 0), 2))));
        OneAction(() => Type($"_-Wall _Style Outside_wall_350_mm _FromCurves _SelID {circle} _Enter _Enter"));
        AssertRight();
        Guid[] walls = Ids(ObjectKind.Wall);
        Assert.That(walls, Has.Length.EqualTo(2));
        PlanView(new BoundingBox(15, -3, 0, 25, 3, 1));
        Save("plan-circle", "Top", "Wireframe");
        foreach (Guid wall in walls)
        {
            Assert.That(ArcsOf(wall), Is.GreaterThan(0), "each half has its layers as arcs");
        }
    }

    [Test]
    public void ADoorInACurvedWallCutsItsLayerArcsInPlan()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,2 4,2 _Enter _Enter", ObjectKind.Wall);
        OneAction(() => Type($"_CurveWall _SelID {wall} _Enter 2,4,0"));
        PlanView(new BoundingBox(-1, 0, 0, 5, 6, 1));
        int before = ArcsOf(wall);
        Door(2, 4);
        int after = ArcsOf(wall);
        Save("plan-curved-door", "Top", "Wireframe");
        Assert.That(after, Is.GreaterThan(before), "the door splits the layer arcs of the curved wall, as it does a straight one");
    }
}
