using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Every row of docs/behaviour/02-openings.md, with Rhino's own commands.</summary>
public sealed class OpeningTests : RhinoTest
{
    private const double Hole = 0.9 * 2.1 * 0.3;

    private static string File(string name) =>
        Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    private static void Open(string file)
    {
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
    }

    [Test]
    public void AnOpeningCutsItsWallAndShowsItsOutlineOnBothFaces()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OneAction(() => Type($"_-Opening {OpeningSize} 2,0.1 _Enter"));
        Guid opening = Ids(ObjectKind.Opening).Single();
        Assert.That(Host(opening), Is.EqualTo(wall));
        AssertVolume(wall, FourMetreWall - Hole);
        AssertBox(opening, new Point3d(1.55, -0.15, 0), new Point3d(2.45, 0.15, 2.1));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(opening).Attributes.LayerIndex].FullPath), Is.EqualTo("Openings"));
        double[] faces = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(opening)).InstanceDefinition.GetObjects()
            .Select(o => ((Curve)o.Geometry).GetBoundingBox(true)).Select(b => b.Min.Y == b.Max.Y ? b.Min.Y : double.NaN).Order().ToArray());
        Assert.That(faces, Is.EqualTo(new[] { -0.15, 0.15 }).Within(1e-9));
    }

    [Test]
    public void SeveralOpeningsCanBePlacedInOneStep()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OneAction(() => Type($"_-Opening {OpeningSize} _Width 0.5 1,0 2,0 3,0 _Enter"));
        AssertVolume(wall, FourMetreWall - (3 * 0.5 * 2.1 * 0.3));
    }

    [Test]
    public void AwayFromWallsItAsksForItsDirectionAndCutsNothing()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Make($"_-Opening {OpeningSize} 2,3 2,5 _Enter", ObjectKind.Opening);
        Assert.That(Host(opening), Is.Null);
        AssertVolume(wall, FourMetreWall);
        AssertBox(opening, new Point3d(1.9, 2.55, 0), new Point3d(2.1, 3.45, 2.1));
        Select(opening);
        OneAction(() => Type("_Move 2,3 1,0"));
        AssertVolume(wall, FourMetreWall - Hole);
    }

    [Test]
    public void TheHoleMovesWithTheOpening()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(1, 0);
        Select(opening);
        OneAction(() => Type("_Move 0,0 2,0"));
        AssertVolume(wall, FourMetreWall - Hole);
        AssertBox(opening, new Point3d(2.55, -0.15, 0), new Point3d(3.45, 0.15, 2.1));
        Select(opening);
        OneAction(() => Type("_Move 0,0,0 0,0,0.3"));
        AssertVolume(wall, FourMetreWall - Hole);
        Assert.That(Setting(opening, "elevation")!.GetValue<double>(), Is.EqualTo(0.3).Within(1e-9));
        Select(opening);
        OneAction(() => Type("_Move 0,0 0,5"));
        AssertVolume(wall, FourMetreWall);
    }

    [Test]
    public void DeletingClosesTheHoleAndDeletingAWallTakesItsOpenings()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        Select(opening);
        OneAction(() => Type("_Delete"));
        AssertVolume(wall, FourMetreWall);
        Type("_Undo");
        AssertVolume(wall, FourMetreWall - Hole);
        Select(wall);
        OneAction(() => Type("_Delete"));
        Assert.That(Exists(opening), Is.False);
    }

    [Test]
    public void EachSideCanBeDragged()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        (string Point, string To, Point3d Min, Point3d Max)[] drags =
        [
            ("StartSide", "1,0,0", new(1, -0.15, 0), new(2.45, 0.15, 2.1)),
            ("EndSide", "3,0,0", new(1, -0.15, 0), new(3, 0.15, 2.1)),
            ("TopSide", "0,0,2.4", new(1, -0.15, 0), new(3, 0.15, 2.4)),
            ("BottomSide", "0,0,1.4", new(1, -0.15, 1.4), new(3, 0.15, 2.4)),
            ("DoorPoint", "2.5,0,0", new(1.5, -0.15, 1.4), new(3.5, 0.15, 2.4)),
        ];
        foreach ((string point, string to, Point3d min, Point3d max) in drags)
        {
            Select(opening);
            OneAction(() => Type($"_MoveObjectPoint _{point} {to}"));
            AssertBox(opening, min, max);
            Vector3d size = max - min;
            AssertVolume(wall, FourMetreWall - (size.X * size.Y * size.Z));
        }
    }

    [Test]
    public void ThePreviewShowsTheOpeningAndTheHole()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OnRhino.Do(() =>
        {
            using Display.PreviewConduit conduit = new(Doc);
            Guid id = Guid.NewGuid();
            conduit.Show(Core.Edits.AddDoor(ObjectKind.Opening, id, [2, 0, 0], null, null, UI.SettingField.Starting(ObjectKind.Opening)));
            Assert.That(conduit.Last!.Objects.Select(o => o.Id), Is.EquivalentTo(new[] { wall, id }));
            Assert.That(conduit.Last.Objects.Single(o => o.Id == id).Lines, Has.Length.EqualTo(2));
            Assert.That(conduit.Last.Objects.Single(o => o.Id == wall).Details, Is.Not.Empty);
        });
        Assert.That(Ids(ObjectKind.Opening), Is.Empty);
    }

    [Test]
    public void WhereHolesOverlapOrTouchTheWallLosesTheirAreaOnce()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(1, 0);
        Opening(1.5, 0);
        AssertVolume(wall, FourMetreWall - (1.4 * 2.1 * 0.3));
        Door(2, 0);
        AssertVolume(wall, FourMetreWall - (1.4 * 2.1 * 0.3) - (0.4 * 2 * 0.3));
        Select(opening);
        Type("_Delete");
        Guid side = Opening(3, 0);
        Select(side);
        // Its side is now exactly where the door's opening ends.
        Type("_Move 3,0 2.8,0");
        AssertRight();
        AssertVolume(wall, FourMetreWall - Hole - (0.4 * 2 * 0.3) - Hole);
    }

    [Test]
    public void AnOpeningAsHighAsTheWallPartsIt()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        Select(opening);
        OneAction(() => Type("_MoveObjectPoint _TopSide 0,0,2.7"));
        AssertVolume(wall, 3.1 * 0.3 * 2.7);
    }

    [Test]
    public void ACutDepthLeavesTheRestOfTheWall()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Make($"_-Opening {OpeningSize} _CutDepth 0.1 _Alignment _Exterior 2,0 _Enter", ObjectKind.Opening);
        AssertVolume(wall, FourMetreWall - (0.9 * 2.1 * 0.1));
        AssertBox(opening, new Point3d(1.55, 0.05, 0), new Point3d(2.45, 0.15, 2.1));
    }

    [Test]
    public void ACutDepthThatIsNotShownIsSaidOnce()
    {
        Guid wall = Wall(0, 0, 4, 0);
        // Deeper than the wall, so nothing is hidden.
        Make($"_-Opening {OpeningSize} _CutDepth 0.5 0.6,0 _Enter", ObjectKind.Opening);
        Assert.That(History, Does.Not.Contain("cut depth is not shown"));
        Guid opening = Make($"_-Opening {OpeningSize} _CutDepth 0.1 2,0 _Enter", ObjectKind.Opening);
        Assert.That(History, Does.Contain("cut depth is not shown"));
        AssertVolume(wall, FourMetreWall - (2 * Hole));
        Select(opening);
        Type("_Move 0,0 0.1,0");
        Assert.That(History, Does.Not.Contain("cut depth is not shown"));
        string Said(string key, string value) => OnRhino.Get(() =>
        {
            RhinoApp.ClearCommandHistoryWindow();
            Models.Find(Doc)!.EditAsAction(key, Core.Edits.Change(ObjectKind.Opening, [opening], key, value));
            return RhinoApp.CommandHistoryWindowText;
        });
        Assert.That(Said("alignment", "exterior"), Does.Not.Contain("cut depth is not shown"));
        Assert.That(Said("alignment", "centre"), Does.Contain("cut depth is not shown"));
        AssertRight();
    }

    [TestCase("_Copy 0,0 10,3 _Enter", TestName = "CopyingAWallWithItsOpening")]
    [TestCase("_Rotate 0,0 37", TestName = "RotatingAWallWithItsOpening")]
    [TestCase("_Mirror 0,5 7,6", TestName = "MirroringAWallWithItsOpening")]
    public void WithItsWall(string command)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(1, 0);
        Select(wall, opening);
        OneAction(() => Type(command));
        Guid[] walls = Ids(ObjectKind.Wall);
        Assert.That(walls.Select(Volume), Is.All.EqualTo(FourMetreWall - Hole).Within(1e-5));
        Assert.That(Ids(ObjectKind.Opening).Select(Host), Is.EquivalentTo(walls));
    }

    [Test]
    public void AnOpeningIsScaledLikeADoor()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        Select(opening);
        OneAction(() => Type("_Scale1D 2,0,0 2 3,0,0"));
        AssertVolume(wall, FourMetreWall - (2 * Hole));
    }

    [Test]
    public void ExplodingLeavesTheOutlineAndClosesTheHole()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        Select(opening);
        OneAction(() => Type("_Explode"));
        Assert.That(Exists(opening), Is.False);
        AssertVolume(wall, FourMetreWall);
        Assert.That(OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Curve).Count()), Is.EqualTo(2));
    }

    [Test]
    public void ItCanBeSavedOpenedAndImported()
    {
        string file = File("opening.3dm");
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        Guid plain = Wall(0, 9, 4, 9);
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        Assert.That(State(), Is.EqualTo(before));
        Select(opening);
        OneAction(() => Type("_Move 0,0 1,0"));
        AssertVolume(wall, FourMetreWall - Hole);
        NewModel(UnitSystem.Millimeters);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Guid made = Ids(ObjectKind.Opening).Single();
        Assert.That(Box(made).Max.X, Is.EqualTo(2450).Within(0.1));
        Assert.That(Ids(ObjectKind.Wall), Has.Member(Host(made)));
        Assert.That(Exists(plain), Is.True);
    }

    [Test]
    public void InAFileItIsAnOrdinaryBlockThatOlderVersionsDoNotTakeForADoor()
    {
        string file = File("opening-plain.3dm");
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        Guid other = Wall(0, 9, 4, 9);
        Type($"_-Save {file} _Enter");
        using File3dm plain = File3dm.Read(file);
        File3dmObject item = plain.Objects.FindId(opening);
        Guid[] parts = plain.AllInstanceDefinitions.FindId(((InstanceReferenceGeometry)item.Geometry).ParentIdefId).GetObjectIds();
        Assert.That(parts.Select(p => plain.Objects.FindId(p).Geometry), Is.All.InstanceOf<Curve>());
        Assert.That(item.Attributes.GetUserString("CurvaLiteDoor"), Is.Null.Or.Empty);
        Assert.That(item.Attributes.GetUserString("CurvaLiteOpening"), Does.Contain("\"kind\":\"opening\""));
        // Version 1 of the data is what Curva Lite 0.1 can read. It refuses these walls, so it cannot fill the hole.
        string Saved(Guid id) => plain.Objects.FindId(id).Attributes.GetUserString("CurvaLiteWall");
        Assert.That(new[] { wall, other }.Select(Saved), Is.All.Contains("\"version\":2"));
    }

    [TestCase(true, TestName = "AnOpeningScalesWithTheUnitOfTheFile")]
    [TestCase(false, TestName = "AnOpeningKeepsItsNumbersInAnotherUnit")]
    public void AnotherUnit(bool scale)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, scale));
        AssertRight();
        double size = scale ? 1000 : 1;
        Assert.That(Box(opening).Max.X, Is.EqualTo(2.45 * size).Within(1e-5 * size));
        Assert.That(Volume(wall) / Math.Pow(size, 3), Is.EqualTo(FourMetreWall - Hole).Within(1e-5));
        Select(opening);
        OneAction(() => Type($"_Move 0,0 {Text(size)},0"));
    }
}
