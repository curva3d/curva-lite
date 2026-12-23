using CurvaLite.Commands;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Each space gets its name when it is made, and a guide grid starts as VisualARQ's does.</summary>
public sealed class SpaceNameTests : GuidesTest
{
    private static string NameOf(Guid space) => Setting(space, "name")!.GetValue<string>();

    [Test]
    public void EachRoomIsNamedRightAfterItsClickAndStartsAsNewSpace()
    {
        Walls(0, 0, 6, 4);
        Wall(3, 0, 3, 4);
        Guid[] before = Ids(ObjectKind.Space);
        OneAction(() => Type("_-Space 1,1 Kitchen 5,1 _Enter _Enter"));
        Guid[] made = [.. Ids(ObjectKind.Space).Except(before)];
        Assert.That(made.Select(NameOf), Is.EquivalentTo(new[] { "Kitchen", "New space" }), "each room is offered as New space, not the last name");
        OneAction(() => Type("_-Space 1,1 Hall _Enter"));
        Assert.That(Ids(ObjectKind.Space).Select(NameOf).Order(), Is.EqualTo(new[] { "Hall", "Kitchen", "New space" }));
    }

    [Test]
    public void EscAtTheNameOfASpaceMakesNoSpace()
    {
        Walls(0, 0, 6, 4);
        TypeThenEscape("_-Space 2,2");
        Assert.That(Ids(ObjectKind.Space), Is.Empty);
    }

    [Test]
    public void AClickInAWallDoesNotAskForAName()
    {
        Walls(0, 0, 6, 4);
        Type("_-Space 3,0 2,2 Study _Enter");
        Assert.That(History, Does.Contain("Click inside a room"));
        Assert.That(Ids(ObjectKind.Space).Select(NameOf), Is.EqualTo(new[] { "Study" }));
    }

    [Test]
    public void CurvesAndSurfacesAreNamedOneAtATime()
    {
        Guid[] curves = OnRhino.Get(() => new[]
        {
            Doc.Objects.AddRectangle(new Rectangle3d(Plane.WorldXY, 3, 3)),
            Doc.Objects.AddRectangle(new Rectangle3d(new Plane(new Point3d(10, 0, 0), Vector3d.ZAxis), 3, 3)),
        });
        OneAction(() => Type($"_-Space _FromCurves _SelID {curves[0]} North _SelID {curves[1]} South _Enter"));
        Assert.That(Ids(ObjectKind.Space).Select(NameOf), Is.EquivalentTo(new[] { "North", "South" }));
        Guid surface = OnRhino.Get(() => Doc.Objects.AddBrep(
            Brep.CreatePlanarBreps(new Rectangle3d(new Plane(new Point3d(20, 0, 0), Vector3d.ZAxis), 3, 3).ToNurbsCurve(), 0.001)[0]));
        OneAction(() => Type($"_-Space _FromSurfaces _SelID {surface} East _Enter"));
        Assert.That(Ids(ObjectKind.Space).Select(NameOf), Does.Contain("East"));
    }

    [Test]
    public void CurvesSelectedBeforeTheCommandAreIgnoredAndEachIsPickedOneAtATime()
    {
        Guid[] curves = OnRhino.Get(() => new[]
        {
            Doc.Objects.AddRectangle(new Rectangle3d(Plane.WorldXY, 3, 3)),
            Doc.Objects.AddRectangle(new Rectangle3d(new Plane(new Point3d(10, 0, 0), Vector3d.ZAxis), 3, 3)),
        });
        Select(curves);
        Type("_-Space _FromCurves _Enter");
        Assert.That(Ids(ObjectKind.Space), Is.Empty, "what was selected before is not made");
        Assert.That(curves.All(Exists), "the curves stay");
    }

    [Test]
    public void AGridStartsWithFourRowsAndSixColumnsLettersAcrossAndNumbersDown()
    {
        OnRhino.Do(GuideGridCommand.Instance.ResetOptions);
        OneAction(() => Type("_-GuideGrid 0,0 10,8"));
        Guid[] guides = Ids(ObjectKind.Guide);
        Assert.That(guides.Select(GuideLabelOf), Is.EquivalentTo(new[] { "A", "B", "C", "D", "E", "F", "1", "2", "3", "4" }));
        Guid first = guides.Single(g => GuideLabelOf(g) == "A"), last = guides.Single(g => GuideLabelOf(g) == "F");
        Assert.That(new[] { Box(first).Center.X, Box(last).Center.X }, Is.EqualTo(new[] { 0.0, 10.0 }).Within(1e-6), "columns run up");
        Assert.That(new[] { Box(guides.Single(g => GuideLabelOf(g) == "1")).Center.Y, Box(guides.Single(g => GuideLabelOf(g) == "4")).Center.Y },
            Is.EqualTo(new[] { 0.0, 8.0 }).Within(1e-6), "rows run across");
    }

    [Test]
    public void TheOptionsOfAGridCanBeSetAtEitherCorner()
    {
        OneAction(() => Type("_-GuideGrid 0,0 _Rows=2 _Columns=3 _FirstRow=7 _FirstColumn=C 10,8"));
        Assert.That(Ids(ObjectKind.Guide).Select(GuideLabelOf), Is.EquivalentTo(new[] { "C", "D", "E", "7", "8" }));
        OneAction(() => Type("_-GuideGrid _Rows=1 _Columns=1 20,0 _Rows=2 _Columns=2 30,8"));
        Assert.That(Ids(ObjectKind.Guide), Has.Length.EqualTo(9));
    }
}
