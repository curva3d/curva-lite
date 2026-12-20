using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Walls, doors and openings that go along with their level.</summary>
public sealed class FollowLevelTests : LevelsTest
{
    /// <summary>Floors at 0, 3 and 6 m.</summary>
    [SetUp]
    public void MakeLevels()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        On("Floor 2", (p, _) => p.AddLevel());
    }

    private Guid WallAt(double y, double elevation, double height) => Make(
        $"_-Wall _Elevation {Text(elevation)} _Height {Text(height)} 0,{Text(y)} 4,{Text(y)} _Enter _Enter", ObjectKind.Wall);

    /// <summary>The bottom and the top of an object.</summary>
    private static (double, double) Heights(Guid id)
    {
        BoundingBox box = Box(id);
        return (Math.Round(box.Min.Z, 6), Math.Round(box.Max.Z, 6));
    }

    private static void Change(ObjectKind kind, Guid id, string key, System.Text.Json.Nodes.JsonNode value) =>
        OnRhino.Do(() => Models.Find(Doc)!.EditAsAction("Change", Core.Edits.Change(kind, [id], key, value)));

    [Test]
    public void AHeightTakesEverythingAboveAlongInOneStep()
    {
        Guid fits = WallAt(0, 0, 3), low = WallAt(5, 0, 2.7), above = WallAt(10, 3, 3);
        Guid door = Make($"_-Door {DoorSize} 2,10,3 2,11,3 _Enter", ObjectKind.Door);
        Guid opening = Make($"_-Opening {OpeningSize} 1,10,3 _Enter", ObjectKind.Opening);
        Guid free = Make($"_-Door {DoorSize} _Elevation 3 20,20 22,20 20,22 _Enter", ObjectKind.Door);
        Assert.That((Host(door), Host(opening), Host(free)), Is.EqualTo(((Guid?)above, (Guid?)above, (Guid?)null)));
        Guid plain = OnRhino.Get(() => Doc.Objects.AddPoint(0, 0, 3));
        double bottom = Box(free).Min.Z;
        double sill = Box(door).Min.Z;
        double volume = Volume(above);
        OneAction(() => Type("Floor 1", r => r.Height = "3.5"));
        Assert.That(Heights(fits), Is.EqualTo((0, 3.5)));
        Assert.That(Heights(low), Is.EqualTo((0, 2.7)));
        Assert.That(Heights(above), Is.EqualTo((3.5, 6.5)));
        Assert.That(new[] { door, opening }.Select(d => Record(d).Point()[2]), Is.All.EqualTo(3.5));
        Assert.That(Box(free).Min.Z, Is.EqualTo(bottom + 0.5).Within(1e-6));
        Assert.That(Box(door).Min.Z, Is.EqualTo(sill + 0.5).Within(1e-6), "moved once");
        AssertVolume(above, volume);
        Assert.That(Box(plain).Min.Z, Is.EqualTo(3), "plain objects stay");
        // Back, and every object is where it was.
        Type("Floor 1", r => r.Height = "3");
        Assert.That((Heights(fits), Heights(above)), Is.EqualTo(((0.0, 3.0), (3.0, 6.0))));
        AssertRight();
    }

    [Test]
    public void ABuildingMovesWithEverythingOnIt()
    {
        Guid[] walls = [WallAt(0, 0, 3), WallAt(5, 3, 3), WallAt(10, 6, 3)];
        OneAction(() => Type("Building", r => r.Elevation = "1.5"));
        Assert.That(walls.Select(Heights), Is.EqualTo(new[] { (1.5, 4.5), (4.5, 7.5), (7.5, 10.5) }));
        OneAction(() => Type("Floor 2", r => r.Elevation = "3.5"));
        Assert.That(walls.Select(Heights), Is.EqualTo(new[] { (1.5, 3.5), (3.5, 7.5), (7.5, 10.5) }));
        string before = Shapes();
        OneAction(() => On("Floor 2", (p, _) => p.Delete()));
        Assert.That(Shapes().Split('\n').SkipLast(1), Is.EqualTo(before.Split('\n').SkipLast(1)), "deleting moves nothing");
    }

    [Test]
    public void BothSwitchesMustBeOn()
    {
        Guid on = WallAt(0, 3, 3), off = WallAt(5, 3, 3), door = Door(2, 5);
        Change(ObjectKind.Wall, off, "link_to_level", false);
        OneAction(() => Type("Floor 1", r => r.Height = "3.5"));
        Assert.That((Heights(on), Heights(off)), Is.EqualTo(((3.5, 6.5), (3.0, 6.0))));
        Assert.That(Record(door).Point()[2], Is.EqualTo(3), "a door stays with its wall");
        OneAction(() => Type("Floor 2", r => r.Linked = false));
        InPanel(p => Assert.That(p.Rows.Select(r => r.Linked), Is.EqualTo(new bool?[] { null, true, false, true })));
        OneAction(() => Type("Floor 1", r => r.Height = "4"));
        Assert.That((Heights(on), Heights(off)), Is.EqualTo(((3.5, 6.5), (3.0, 6.0))));
    }

    [Test]
    public void JoinedWallsStayJoined()
    {
        Guid a = WallAt(0, 3, 3);
        Guid b = Make("_-Wall _Elevation 3 _Height 3 4,0 4,3 _Enter _Enter", ObjectKind.Wall);
        double[] volumes = [Volume(a), Volume(b)];
        Assert.That(Box(a).Max.X, Is.EqualTo(4.15).Within(1e-5));
        OneAction(() => Type("Floor 1", r => r.Height = "3.5"));
        Assert.That(new[] { Volume(a), Volume(b) }, Is.EqualTo(volumes).Within(1e-5));
        OneAction(() => Type("Floor 2", r => r.Height = "4"));
        Assert.That((Heights(a), Heights(b)), Is.EqualTo(((3.5, 7.5), (3.5, 7.5))));
        Assert.That(Box(a).Max.X, Is.EqualTo(4.15).Within(1e-5));
    }

    /// <summary>The same as when the height of the wall is typed.</summary>
    [TestCase(1.5)]
    [TestCase(0.5)]
    public void ADoorThatIsTooHighIsHandledAsByHand(double height)
    {
        Guid wall = WallAt(0, 0, 3);
        Guid door = Door(2, 0);
        Type("Floor 1", r => r.Height = Text(height));
        AssertRight();
        (double, double) byLevel = Heights(wall);
        string shapes = Shapes();
        Type("_Undo");
        Change(ObjectKind.Wall, wall, "height", height);
        Assert.That(Heights(wall), Is.EqualTo(byLevel));
        Assert.That(Shapes().Split('\n').SkipLast(1), Is.EqualTo(shapes.Split('\n').SkipLast(1)));
        Assert.That(Exists(door), Is.True);
    }

    /// <summary>Records and a list as earlier builds wrote them: without the switches.</summary>
    [Test]
    public void AFileOfAnOlderVersionFollowsToo()
    {
        Guid wall = WallAt(0, 3, 3);
        Guid door = Door(2, 0);
        string file = File("older.3dm");
        OnRhino.Do(() =>
        {
            foreach (Rhino.DocObjects.RhinoObject item in new[] { wall, door }.Select(Doc.Objects.FindId).ToArray())
            {
                string key = item.Id == wall ? "CurvaLiteWall" : "CurvaLiteDoor";
                string old = item.Attributes.GetUserString(key).Replace(",\"link_to_level\":true", "");
                Assert.That(old, Does.Not.Contain("link"));
                Rhino.DocObjects.ObjectAttributes attributes = item.Attributes.Duplicate();
                attributes.SetUserString(key, old);
                Models.Find(Doc)!.Writing(() => Doc.Objects.ModifyAttributes(item, attributes, true));
            }
            string list = Doc.Strings.GetValue("CurvaLite", "Levels").Replace(",\"linked\":true", "");
            Assert.That(list, Does.Not.Contain("link"));
            Doc.Strings.SetString("CurvaLite", "Levels", list);
        });
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False);
        AssertRight();
        Assert.That(Setting(wall, "height")!.GetValue<double>(), Is.EqualTo(3));
        OneAction(() => Type("Floor 1", r => r.Height = "3.5"));
        Assert.That((Heights(wall), Record(door).Point()[2]), Is.EqualTo(((3.5, 6.5), 3.5)));
    }

    [TestCase(true, "0.004", 0.004, 0.003)]
    [TestCase(false, "4", 4, 3)]
    public void AfterAnotherUnitObjectsStillStandOnTheirLevel(bool scale, string height, double bottom, double size)
    {
        Guid first = WallAt(0, 0, 3), second = WallAt(5, 3, 3);
        Guid free = Make($"_-Door {DoorSize} 20,20 22,20 20,22 _Enter", ObjectKind.Door);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Kilometers, scale));
        OnRhino.WaitUntilIdle();
        AssertRight();
        double stands = Box(free).Min.Z;
        OneAction(() => Type("Floor 1", r => r.Height = height));
        (double, double) Exact(Guid id) => (Box(id).Min.Z, Box(id).Max.Z);
        Assert.That(Exact(first), Is.EqualTo((0.0, bottom)).Within(1e-9));
        Assert.That(Exact(second), Is.EqualTo((bottom, bottom + size)).Within(1e-9));
        Assert.That(Box(free).Min.Z, Is.EqualTo(stands).Within(1e-9));
    }
}
