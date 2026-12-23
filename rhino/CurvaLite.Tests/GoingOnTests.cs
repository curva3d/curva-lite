using NUnit.Framework;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Commands that go on with the next object, what was selected before them, and what new objects start with.</summary>
public sealed class GoingOnTests : GuidesTest
{
    private static Guid Line(double x1, double y1, double x2, double y2) =>
        OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)));

    [TestCase("0,0 4,3 10,0 14,3 20,0 24,3 _Enter", 3, TestName = "RectanglesUntilEnter")]
    [TestCase("_3Point 0,0 4,0 4,3 10,0 14,0 14,3 _Enter", 2, TestName = "ThreePointsUntilEnter")]
    [TestCase("0,0 4,3 10,0 14,3 !", 2, TestName = "WhatIsDrawnStaysAfterEsc")]
    [TestCase("0,0 0,3 10,0 14,3 _Enter", 1, TestName = "ASlabThatCannotBeDoesNotEndTheCommand")]
    public void Slabs(string clicks, int count)
    {
        OneAction(() => Type($"_-FloorSlab {clicks}"));
        Assert.That(Ids(ObjectKind.Slab), Has.Length.EqualTo(count));
    }

    [Test]
    public void SlabsFromCurvesGoOnToo()
    {
        Guid[] curves = [Square(0, 0, 4, 4), Square(6, 0, 9, 4)];
        OneAction(() => Type($"_-FloorSlab _FromCurves _SelID {curves[0]} _Enter _SelID {curves[1]} _Enter _Enter"));
        Assert.That(Ids(ObjectKind.Slab), Has.Length.EqualTo(2));
    }

    [TestCase("_-Wall", ObjectKind.Wall)]
    [TestCase("_-CurtainWall", ObjectKind.CurtainWall)]
    [TestCase("_-Beam", ObjectKind.Beam)]
    [TestCase("_-Railing", ObjectKind.Railing)]
    [TestCase("_-Guide", ObjectKind.Guide)]
    public void ObjectsFromCurvesGoOnAsSlabsDo(string command, object kind)
    {
        (Guid first, Guid second) = (Line(0, 0, 4, 0), Line(0, 5, 4, 5));
        // Guides ask for the first label after the curves are in, so the Enters come in another order.
        string keys = (ObjectKind)kind == ObjectKind.Guide
            ? $"_SelID {first} _SelID {second} _Enter _Enter _Enter"
            : $"_SelID {first} _Enter _SelID {second} _Enter _Enter";
        OneAction(() => Type($"{command} _FromCurves {keys}"));
        Assert.That(Ids((ObjectKind)kind), Has.Length.EqualTo(2));
    }

    [Test]
    public void UndoTakesTheLastWallBackWhileDrawing()
    {
        OneAction(() => Type("_-Wall 0,0 4,0 4,3 _Undo 4,5 _Enter _Enter"));
        Assert.That(Ids(ObjectKind.Wall).Select(w => Round(Box(w))), Is.EquivalentTo(new[] { (4, 0), (4, 5) }));
        Type("_Undo");
        Assert.That(Ids(ObjectKind.Wall), Is.Empty);
        // Before the first wall it takes back the start.
        OneAction(() => Type("_-Wall 0,0 _Undo 10,0 14,0 _Enter _Enter"));
        Assert.That(Box(Ids(ObjectKind.Wall).Single()).Min.X, Is.EqualTo(10).Within(0.2));
        // All of them can be taken back.
        Type("_Undo");
        Type("_-Wall 0,0 4,0 _Undo _Undo 20,0 24,0 _Enter _Enter");
        Assert.That(Box(Ids(ObjectKind.Wall).Single()).Min.X, Is.EqualTo(20).Within(0.2));
    }

    [Test]
    public void CloseDrawsTheLastWallBackToTheStart()
    {
        OneAction(() => Type("_-Wall 0,0 4,0 4,3 _Close"));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(3));
        Assert.That(OnRhino.Get(() => Command.InCommand()), Is.False, "a closed run is done");
        // A click on the start closes it too.
        OneAction(() => Type("_-Wall 10,0 14,0 14,3 10,0"));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(6));
        Assert.That(OnRhino.Get(() => Command.InCommand()), Is.False);
        Type("_-Wall 0,9 4,9 _Enter _Enter");
        Assert.That(History, Does.Not.Contain("Close"), "there is nothing to close with two points");
        Type("_-Wall 20,0 24,0 24,3 _Enter _Enter");
        Assert.That(History, Does.Contain("Next point ( Close  Undo  "));
    }

    /// <summary>An elevation that stayed put a slab at a height that nobody expected.</summary>
    [TestCase("_Wall", "0,0 4,0 _Enter _Enter", "0,5 4,5 _Enter _Enter", ObjectKind.Wall, "_Height=2", "height", "2.0", 0.0)]
    [TestCase("_FloorSlab", "0,0 4,3 _Enter", "10,0 14,3 _Enter", ObjectKind.Slab, "_Alignment=_Bottom", "alignment", "bottom", 0.0)]
    [TestCase("_Column", "0,0 _Enter _Enter", "5,0 _Enter _Enter", ObjectKind.Column, "_Height=2", "height", "2.0", 0.0)]
    public void TheNextCommandStartsAtItsOwnHeightAndKeepsTheSizes(
        string command, string first, string next, object kind, string size, string key, string value, double elevation)
    {
        string raised = (ObjectKind)kind == ObjectKind.Slab ? "" : "_Elevation=3";
        Type($"{command} {raised} {size} {first}");
        Guid[] before = Ids((ObjectKind)kind);
        Type($"{command} {next}");
        Guid made = Ids((ObjectKind)kind).Except(before).Single();
        Assert.That(Setting(made, "elevation")!.GetValue<double>(), Is.EqualTo(elevation));
        Assert.That(Setting(made, key)!.ToString(), Is.EqualTo(value));
        if (raised.Length > 0)
        {
            Assert.That(Setting(before.Single(), "elevation")!.GetValue<double>(), Is.EqualTo(3));
        }
    }

    [TestCase("_-Wall", ObjectKind.Wall)]
    [TestCase("_-CurtainWall", ObjectKind.CurtainWall)]
    [TestCase("_-Beam", ObjectKind.Beam)]
    [TestCase("_-Railing", ObjectKind.Railing)]
    [TestCase("_-Guide", ObjectKind.Guide)]
    public void SelectedCurvesAreUsedAtOnce(string command, object kind)
    {
        Select(Line(0, 0, 4, 0), Line(0, 5, 4, 5));
        OneAction(() => Type($"{command} _FromCurves _Enter{((ObjectKind)kind == ObjectKind.Guide ? " _Enter" : "")}"));
        Assert.That(Ids((ObjectKind)kind), Has.Length.EqualTo(2));
        Assert.That(OnRhino.Get(() => Command.InCommand()), Is.False);
    }

    [TestCase("_-FloorSlab _FromCurves _Enter", ObjectKind.Slab, false)]
    [TestCase("_-FloorSlab _FromSurface _Enter", ObjectKind.Slab, true)]
    [TestCase("_-Space _FromCurves _Enter _Enter", ObjectKind.Space, false)]
    [TestCase("_-Space _FromSurfaces _Enter _Enter", ObjectKind.Space, true)]
    public void SelectedAreasAreUsedAtOnce(string command, object kind, bool isSurface)
    {
        Guid[] areas = [Square(0, 0, 4, 4), Square(6, 0, 9, 4)];
        if (isSurface)
        {
            areas = OnRhino.Get(() => areas.Select(id =>
                Doc.Objects.AddBrep(Brep.CreatePlanarBreps((Curve)Doc.Objects.FindId(id).Geometry, 0.001)[0])).ToArray());
        }
        // Something else that is selected does not count.
        Select([.. areas, Line(20, 0, 24, 0)]);
        OneAction(() => Type(command));
        Assert.That(Ids((ObjectKind)kind), Has.Length.EqualTo(2));
    }

    [TestCase("_-Door 2,0 2,1 _Enter", ObjectKind.Door, 0.9, 2.0, 0.0)]
    [TestCase("_-Window 2,0 2,1 _Enter", ObjectKind.Window, 0.9, 1.0, 1.0)]
    [TestCase("_-Opening 2,0 _Enter", ObjectKind.Opening, 0.9, 1.0, 0.0)]
    public void NewObjectsStartWithTheseSizes(string macro, object kind, double width, double height, double elevation)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid made = Make(macro, (ObjectKind)kind);
        AssertVolume(wall, FourMetreWall - (width * height * 0.3));
        Assert.That(Setting(made, "elevation")!.GetValue<double>(), Is.EqualTo(elevation));
    }

    [Test]
    public void ANewStairStartsWithFifteenSteps()
    {
        Guid stair = Make("_-Stair 0,0 9,0 _Enter", ObjectKind.Stair);
        Assert.That((Known(stair).Sizes!.Stair!.Steps, Setting(stair, "tread")!.GetValue<double>()), Is.EqualTo((15, 0.25)));
    }

    private static (int X, int Y) Round(BoundingBox box) => ((int)Math.Round(box.Max.X - 0.15), (int)Math.Round(box.Max.Y - 0.1));
}
