using CurvaLite.Core;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Where walls of the same style join, no line is between them where they are cut or drawn.</summary>
public sealed class JointTests : DrawingsTest
{
    private const string Layered = "Outside_wall_350_mm";
    private const string Plain = "Generic_300_mm";

    private static readonly BoundingBox Area = new(-1, -3, 0, 8, 4, 0);

    private static readonly TestCaseData[] Joined =
    [
        .. new[] { Plain, Layered }.SelectMany(style => new[]
        {
            Case("Corner", style, 1, "0,0 4,0 4,3"),
            Case("SharpCorner", style, 1, "0,0 4,0 1,2"),
            Case("InLine", style, 1, "0,0 3,0", "3,0 6,0"),
            Case("TJoint", style, 1, "0,0 6,0", "3,0 3,3"),
            Case("SlantingTJoint", style, 1, "0,0 6,0", "3,0 5,3"),
            Case("Crossing", style, 1, "0,0 6,0", "3,-2 3,2"),
            Case("SlantingCrossing", style, 1, "0,0 6,0", "2,-2 4,2"),
            Case("ThreeEnds", style, 1, "0,0 3,0 6,0", "3,0 3,3"),
            Case("FourEnds", style, 1, "0,0 3,0 6,0", "3,-2 3,0 3,2"),
            Case("Room", style, 2, "0,0 4,0 4,3 0,3 0,0"),
        }),
    ];

    private static TestCaseData Case(string name, string style, int outlines, params string[] walls) =>
        new TestCaseData(style, outlines, walls).SetName($"{{m}}_{name}_{style}");

    private Guid[] Walls(string style, params string[] lines)
    {
        Guid[] before = Ids(ObjectKind.Wall);
        foreach (string line in lines)
        {
            Type($"_-Wall _Style {style} {line} _Enter _Enter");
        }
        AssertRight();
        return [.. Ids(ObjectKind.Wall).Except(before)];
    }

    private Guid PlanOfArea() => Plan(Area.Min.X, Area.Min.Y, Area.Max.X, Area.Max.Y, 20, 0);

    private static bool HasLineAt(Guid plan, PartKind kind, double x, double y) => HasLine(plan, kind, x - Area.Min.X, y - Area.Min.Y);

    private static bool IsFilledAt(Guid plan, double x, double y) => IsFilled(plan, x - Area.Min.X, y - Area.Min.Y);

    private static double AreaOf(IEnumerable<Curve> outlines) => outlines.Select(c => AreaMassProperties.Compute(c).Area).OrderDescending()
        .Select((a, i) => i == 0 ? a : -a).Sum();

    /// <summary>The outline is closed, goes around all walls together, and nothing is missing or counted twice.</summary>
    [TestCaseSource(nameof(Joined))]
    public void JoinedWallsHaveOneOutline(string style, int outlines, string[] walls)
    {
        double area = Walls(style, walls).Sum(Volume) / 2.7;
        Guid plan = PlanOfArea();
        Curve[] cut = [.. Parts(plan, PartKind.Cut).Cast<Curve>()];
        Assert.That(cut, Has.Length.EqualTo(outlines), string.Join("\n", cut.Select(c => c.GetBoundingBox(true))));
        Assert.That(cut.Select(c => c.IsClosed), Is.All.True);
        Assert.That(AreaOf(cut), Is.EqualTo(area).Within(1e-3));
        Hatch[] fills = [.. Parts(plan, PartKind.Fill).Cast<Hatch>()];
        Assert.That(fills, Has.Length.EqualTo(1), "one fill");
        Assert.That(AreaOf(fills[0].Get3dCurves(true).Concat(fills[0].Get3dCurves(false))), Is.EqualTo(area).Within(1e-3));
        Assert.That(Parts(plan, PartKind.Beyond), Is.Empty);
    }

    [Test]
    public void WallsOfDifferentStylesKeepTheLine()
    {
        Walls(Plain, "0,0 6,0");
        Walls(Layered, "3,0 3,3");
        Walls(Plain, "6,0 6,3");
        Guid plan = PlanOfArea();
        Assert.That(HasLineAt(plan, PartKind.Cut, 3, 0.15), "a T joint of two styles");
        Assert.That(HasLineAt(plan, PartKind.Cut, 6, 0), Is.False, "a corner of one style");
        Assert.That(Parts(plan, PartKind.Cut).Cast<Curve>().Select(c => c.IsClosed), Is.All.True);
        Assert.That(IsFilledAt(plan, 3, 1) && IsFilledAt(plan, 5, 0));
    }

    /// <summary>Walls that only lie against each other do not join.</summary>
    [Test]
    public void WallsSideBySideKeepTheLine()
    {
        Walls(Plain, "0,0 4,0", "0,0.3 4,0.3");
        Guid plan = PlanOfArea();
        Assert.That(HasLineAt(plan, PartKind.Cut, 2, 0.15));
        Assert.That(Parts(plan, PartKind.Cut), Has.Length.EqualTo(2));
    }

    [Test]
    public void LayerLinesRunOn()
    {
        Walls(Layered, "0,0 3,0", "3,0 6,0", "6,0 6,3");
        Guid plan = PlanOfArea();
        // The middle of the wall is its line: the layers are 20, 120, 200 and 10 mm thick, from the right.
        double[] between = [-0.155, -0.035, 0.165];
        Assert.That(between.Select(y => HasLineAt(plan, PartKind.Layer, 3, y)), Is.All.True);
        Assert.That(between.Select(y => HasLineAt(plan, PartKind.Layer, 6 - y, y)), Is.All.True, "up to the corner");
    }

    [Test]
    public void DoorsNextToAJointStayOpen()
    {
        Walls(Plain, "0,0 6,0", "3,0 3,3");
        Door(3.6, 0);
        Guid plan = PlanOfArea();
        Assert.That(IsFilledAt(plan, 3.6, 0), Is.False);
        Assert.That(HasLineAt(plan, PartKind.Cut, 3, 0.15), Is.False);
        Assert.That(Parts(plan, PartKind.Cut).Cast<Curve>().Select(c => c.IsClosed), Is.All.True);
    }

    /// <summary>Also where they are not cut: the tops of low walls in a plan, and the faces of walls in a section.</summary>
    [Test]
    public void WhatLiesFurtherAwayHasNoLineWhereItIsFlat()
    {
        Type("_-Wall _Height 1 0,0 3,0 _Enter _Enter");
        Type("_-Wall _Height 1 3,0 6,0 6,3 _Enter _Enter");
        Type("_-Wall _Height 0.6 1,0 1,3 _Enter _Enter");
        Guid plan = PlanOfArea();
        Assert.That(HasLineAt(plan, PartKind.Beyond, 2, 0.15) && HasLineAt(plan, PartKind.Beyond, 6.15, 2), "the sides");
        Assert.That(HasLineAt(plan, PartKind.Beyond, 3, 0), Is.False, "in line");
        Assert.That(HasLineAt(plan, PartKind.Beyond, 6, 0), Is.False, "in the corner");
        Assert.That(HasLineAt(plan, PartKind.Beyond, 1, 0.15), "to a wall that is lower");
        Line(-1, -2, 7, -2, 3, 2, "S1");
        Guid section = SectionOf("S1", 20, 10);
        Assert.That(HasLine(section, PartKind.Beyond, 2, 1), "the top");
        Assert.That(HasLine(section, PartKind.Beyond, 4, 0.5), Is.False, "in line");
        Assert.That(HasLine(section, PartKind.Beyond, 7, 0.5), Is.False, "the face goes on to the corner");
        Assert.That(HasLine(section, PartKind.Beyond, 7.15 - 0.01, 0.5) || HasLine(section, PartKind.Beyond, 7, 1), "the corner itself");
    }

    [Test]
    public void ASectionHasNoLineBetweenJoinedWalls()
    {
        Walls(Plain, "0,0 3,0");
        Type("_-Wall _Height 1.5 3,0 6,0 _Enter _Enter");
        Line(-1, 0, 7, 0, 3, 2, "S1");
        Guid section = SectionOf("S1", 20, 10);
        Assert.That(HasLine(section, PartKind.Cut, 4, 0.8), Is.False, "between them");
        Assert.That(HasLine(section, PartKind.Cut, 4, 2), "above the lower one");
        Curve cut = Parts(section, PartKind.Cut).Cast<Curve>().Single();
        Assert.That(cut.IsClosed);
        Assert.That(AreaOf([cut]), Is.EqualTo((3 * 2.7) + (3 * 1.5)).Within(1e-3));
    }

    /// <summary>A wall of one floor stands on one of the floor below. They do not join.</summary>
    [Test]
    public void WallsOnTopOfEachOtherKeepTheLine()
    {
        Walls(Plain, "0,0 3,0");
        Type("_-Wall _Elevation 2.7 0,0 3,0 _Enter _Enter");
        Line(-1, 0, 4, 0, 2, 2, "S1");
        Assert.That(HasLine(SectionOf("S1", 20, 10), PartKind.Cut, 2, 2.7));
    }

    [Test]
    public void AChangeOfStyleMakesADrawingOutOfDate()
    {
        Walls(Plain, "0,0 3,0", "3,0 6,0");
        Guid plan = PlanOfArea();
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        // The other style has the same layers, so the walls keep their shape.
        LayerStyle other = new("Other 300 mm", 2.7, [.. OnRhino.Get(() => StyleStore.Of(Doc)).First(s => s.Name == "Generic 300 mm").Layers]);
        OnRhino.Do(() => Models.For(Doc).EditAsAction(
            "Style", Edits.AddStyle(other), Edits.Change(ObjectKind.Wall, Ids(ObjectKind.Wall)[..1], "style", other.Name)));
        Assert.That(Note(plan), Does.StartWith("Out of date"));
    }

    [TestCase(false, TestName = "FloorPlansAndLiveSectionsHaveNoLineBetweenJoinedWalls")]
    [TestCase(true, TestName = "FloorPlansAndLiveSectionsHaveNoLineBetweenJoinedWallsWhenSelected")]
    public void InViews(bool isSelected)
    {
        Guid[] walls = Walls(Plain, "0,0 6,0 6,3", "3,0 3,3");
        Guid other = Walls("Partition_100_mm", "1,0 1,3")[0];
        MakeBlack([.. walls, other]);
        Guid line = Line(3, -1, 3, 4, 0.5, 0);
        Show("Top", new BoundingBox(-0.5, -0.5, 0, 7, 3.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select(isSelected ? walls : []);
        System.Drawing.Color edge = Colour("Top", new Point3d(2, 0.15, 1.4)), fill = Colour("Top", new Point3d(2, 0.04, 1.4));
        Assert.That(fill, Is.Not.EqualTo(edge));
        Assert.That(Colours("Top", new Point3d(3, 0.15, 1.4)), Is.All.EqualTo(fill), "a T joint in a floor plan");
        Assert.That(Colours("Top", new Point3d(6, 0, 1.4)), Is.All.EqualTo(fill), "a corner in a floor plan");
        Assert.That(Colours("Top", new Point3d(1, 0.15, 1.4)), Has.Some.EqualTo(edge).Or.Some.EqualTo(Colour("Top", new Point3d(0.95, 2, 1.4))), "another style");
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        Show("Right", new BoundingBox(3, -0.5, 0, 3, 3.5, 2.7));
        Section(line, p => p.ToggleLive());
        Select(isSelected ? walls : []);
        Assert.That(Colour("Right", new Point3d(3, 0.04, 1.3)), Is.EqualTo(fill));
        Assert.That(Colours("Right", new Point3d(3, 0.15, 1.3)), Is.All.EqualTo(fill), "a T joint in a live section");
        Assert.That(Colours("Right", new Point3d(3, -0.15, 1.3)), Has.Some.EqualTo(edge), "the outside");
    }

    /// <summary>A wall that is hidden is not joined with in the view.</summary>
    [Test]
    public void AHiddenWallLeavesAClosedOutline()
    {
        Guid[] walls = Walls(Plain, "0,0 6,0", "3,0 3,3");
        MakeBlack(walls);
        Show("Top", new BoundingBox(-0.5, -0.5, 0, 7, 3.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        System.Drawing.Color edge = Colour("Top", new Point3d(2, 0.15, 1.4));
        Assert.That(Colours("Top", new Point3d(3, 0.15, 1.4)), Has.None.EqualTo(edge));
        OnRhino.Do(() => Doc.Objects.Hide(walls[1], true));
        Assert.That(Colours("Top", new Point3d(3, 0.15, 1.4)), Has.Some.EqualTo(edge));
    }

    [Test]
    public void JointsLookRight()
    {
        if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES")))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        Walls(Layered, "0,0 8,0 8,6 0,6 0,0", "0,3 4,3", "4,0 4,6");
        Walls("Partition_100_mm", "4,4 8,4", "6,4 6,6");
        Door(2, 0);
        Door(2, 3);
        Opening(6, 0);
        Plan(-1, -2, 9, 7, 12, 0);
        SavePicture("plan-drawing-joints.png", new BoundingBox(12, 0, 0, 23, 9, 0));
    }

    /// <summary>The colours across a place.</summary>
    private static System.Drawing.Color[] Colours(string view, Point3d at)
    {
        return [.. Enumerable.Range(-4, 9).Select(i => Colour(view, at + (Vector3d.YAxis * i * 0.01)))];
    }

    private static void MakeBlack(Guid[] ids) => OnRhino.Do(() =>
    {
        foreach (RhinoObject item in ids.Select(Doc.Objects.FindId))
        {
            item.Attributes.ObjectColor = System.Drawing.Color.Black;
            item.Attributes.ColorSource = ObjectColorSource.ColorFromObject;
            item.CommitChanges();
        }
    });
}
