using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Drawing walls and placing doors.</summary>
public sealed class DrawingTests : RhinoTest
{
    [Test]
    public void AWallHasItsStartingSize()
    {
        Guid wall = Wall(0, 0, 4, 0);
        AssertBox(wall, new Point3d(0, -0.15, 0), new Point3d(4, 0.15, 2.7));
        AssertVolume(wall, FourMetreWall);
    }

    [Test]
    public void ARunOfWallsIsJoinedAndOneUndoTakesAllBack()
    {
        OneAction(() => Type("_-Wall 0,0 4,0 4,3 0,3 _Enter 10,0 12,0 _Enter _Enter"));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(4));
        // The middle wall has a mitre at both ends.
        Assert.That(Ids(ObjectKind.Wall).Select(Volume), Has.One.EqualTo(3 * 0.3 * 2.7).Within(1e-5));
    }

    [TestCase("0,5", TestName = "ALengthAndADirection")]
    [TestCase("3 1,5", TestName = "ATypedLength")]
    [TestCase("<90 1,3", TestName = "ATypedAngle")]
    [TestCase("r3,4", TestName = "ARelativePoint")]
    [TestCase("r5<30", TestName = "ARelativePolarPoint")]
    public void TypedPointsWorkAsInRhinosOwnLine(string typed)
    {
        Type($"_Line 1,1 {typed}");
        Curve line = OnRhino.Get(() => (Curve)Doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.Curve).Single().Geometry.Duplicate());
        Guid wall = Make($"_-Wall 1,1 {typed} _Enter _Enter", ObjectKind.Wall);
        double[] end = OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.WallHandles!.End);
        Assert.That(new Point3d(end[0], end[1], 0).DistanceTo(line.PointAtEnd), Is.LessThan(1e-9));
    }
    [Test]
    public void SettingsCanBeTyped()
    {
        Guid wall = Make("_-Wall _Height 3 _Alignment _Left 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        AssertBox(wall, new Point3d(0, -0.3, 0), new Point3d(4, 0, 3));
    }

    [Test]
    public void EscKeepsTheWalls()
    {
        Type("_-Wall 0,0 4,0 ! _SelNone");
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(1));
        AssertRight();
    }

    [Test]
    public void TheRealSizeStaysTheSameInMillimetres()
    {
        NewModel(UnitSystem.Millimeters);
        Guid wall = Wall(0, 0, 4000, 0);
        Guid door = Door(2000, 100);
        BoundingBox box = Box(wall);
        Assert.That(box.Max.DistanceTo(new Point3d(4000, 150, 2700)), Is.LessThan(0.01));
        Assert.That(Volume(wall), Is.EqualTo((FourMetreWall - DoorOpening) * 1e9).Within(1e4));
        Assert.That(Host(door), Is.EqualTo(wall));
    }

    [Test]
    public void ADoorNearAWallGoesIntoItAndCutsIt()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OneAction(() => Type("_-Door 2,0.25 2,-1 _Enter"));
        Guid door = Ids(ObjectKind.Door).Single();
        Assert.That(Host(door), Is.EqualTo(wall));
        Assert.That(Setting(door, "opens_to")!.GetValue<string>(), Is.EqualTo("right"));
        AssertVolume(wall, FourMetreWall - DoorOpening);
    }

    [Test]
    public void ADoorAwayFromWallsStandsFree()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Make("_-Door 2,3 2,5 0,3 _Enter", ObjectKind.Door);
        Assert.That(Host(door), Is.Null);
        AssertVolume(wall, FourMetreWall);
        BoundingBox box = Box(door);
        Assert.That(box.Max.Y - box.Min.Y, Is.GreaterThan(0.69), "it runs along y");
    }

    [Test]
    public void AWallThatIsTooShortIsRefused()
    {
        Type("_-Wall 0,0 0.001,0 4,0 _Enter _Enter");
        Assert.That(History, Does.Contain("too short"));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(1));
        AssertRight();
    }

    [Test]
    public void ADoorAtTheEndOfAWallCutsWhatIsLeft()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(4.1, 0);
        AssertVolume(wall, FourMetreWall - (0.25 * 2 * 0.3));
    }
}