using System.Runtime.InteropServices;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>Saving, opening, and bringing walls and doors from one file to another.</summary>
public sealed class SharingTests : RhinoTest
{
    private static string File(string name) =>
        Path.Combine(Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    private static void Open(string file)
    {
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
    }

    private (Guid Wall, Guid Door) SaveAPlan(string file)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Wall(4, 0, 4, 3);
        Guid door = Door(1, 0);
        Type($"_-Save {file} _Enter");
        return (wall, door);
    }

    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("saved.3dm");
        (Guid wall, Guid door) = SaveAPlan(file);
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Select(door);
        OneAction(() => Type("_Move 0,0 1,0"));
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,0.1"));
        AssertVolume(wall, Volume(wall));
    }

    [Test]
    public void WithoutCurvaLiteTheFileHasOrdinaryBlocks()
    {
        string file = File("plain.3dm");
        (Guid wall, _) = SaveAPlan(file);
        // This reads the file with Rhino's file library, where no plug-in takes part.
        using File3dm plain = File3dm.Read(file);
        File3dmObject[] blocks = [.. plain.Objects.Where(o => o.Geometry is InstanceReferenceGeometry)];
        Assert.That(blocks, Has.Length.EqualTo(3));
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)blocks.Single(b => b.Id == wall).Geometry;
        Guid[] parts = plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds();
        Brep[] solids = [.. parts.Select(p => (Brep)plain.Objects.FindId(p).Geometry)];
        Assert.That(solids.All(s => s.IsSolid && s.IsValid), Is.True);
        Assert.That(solids.Sum(s => s.GetVolume()), Is.EqualTo(FourMetreWall - DoorOpening).Within(1e-5));
        Assert.That(plain.AllInstanceDefinitions.Count, Is.EqualTo(3), "no unused definitions in the file");
    }

    [TestCase(UnitSystem.Meters, 1, TestName = "AFileCanBeImported")]
    [TestCase(UnitSystem.Millimeters, 1000, TestName = "AFileInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit, double scale)
    {
        string file = File($"import{scale}.3dm");
        (Guid wall, Guid door) = SaveAPlan(file);
        NewModel(unit);
        Type($"_-Import {file} _Enter");
        AssertRight();
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(2));
        Assert.That(Box(wall).Max.X, Is.EqualTo(4.15 * scale).Within(1e-4 * scale));
        Assert.That(Volume(wall) / Math.Pow(scale, 3), Is.EqualTo(FourMetreWall - DoorOpening).Within(1e-5));
        Select(door);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        // The same file again: these are copies, with a wall and an opening of their own.
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Ids(ObjectKind.Door).Select(Host).Distinct().Count(), Is.EqualTo(2));
    }

    [Test]
    public void OnlyADoorFromAnotherFileGoesIntoTheWallThatIsHere()
    {
        string file = File("door.3dm");
        Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Select(door);
        Type($"_-Export {file} _Enter");
        NewModel(UnitSystem.Meters);
        Guid wall = Wall(0, 0.1, 6, 0.1);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Host(door), Is.EqualTo(wall));
        AssertVolume(wall, (6 * 0.3 * 2.7) - DoorOpening);
        NewModel(UnitSystem.Meters);
        Type($"_-Import {file} _Enter");
        AssertRight();
        // It stands free. It still knows its wall, in case that comes as well.
        Assert.That(Exists(Host(door)!.Value), Is.False);
    }

    [TestCase(UnitSystem.Meters, TestName = "PastingThroughTheClipboard")]
    [TestCase(UnitSystem.Millimeters, TestName = "PastingThroughTheClipboardInAnotherUnit")]
    public void Pasted(UnitSystem unit)
    {
        if (Environment.GetEnvironmentVariable("CURVALITE_TEST_CLIPBOARD") != "1")
        {
            Assert.Ignore("This replaces what the user copied. Run tools/test-rhino.ps1 -Clipboard.");
        }
        if (!OpenClipboard(IntPtr.Zero))
        {
            Assert.Ignore("Windows does not give access to the clipboard, as when the screen is locked.");
        }
        CloseClipboard();
        Wall(0, 0, 4, 0);
        Door(1, 0);
        Type("_SelAll _CopyToClipboard");
        OneAction(() => Type("_Paste"));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(2));
        NewModel(unit);
        Type("_Paste");
        AssertRight();
        Guid wall = Ids(ObjectKind.Wall).Single();
        Assert.That(Host(Ids(ObjectKind.Door).Single()), Is.EqualTo(wall));
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        Assert.That(Volume(wall) / Math.Pow(scale, 3), Is.EqualTo(FourMetreWall - DoorOpening).Within(1e-5));
    }

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [Test]
    public void AFileChangedWithoutCurvaLiteIsPutRight()
    {
        string file = File("changed.3dm");
        (Guid wall, Guid door) = SaveAPlan(file);
        string changed = File("changed2.3dm");
        Guid copy = Guid.NewGuid();
        using (File3dm plain = File3dm.Read(file))
        {
            // Move the wall and copy the door, as someone without the plug-in would.
            File3dmObject item = plain.Objects.FindId(wall);
            InstanceReferenceGeometry old = (InstanceReferenceGeometry)item.Geometry;
            ObjectAttributes attributes = item.Attributes.Duplicate();
            InstanceReferenceGeometry moved = new(old.ParentIdefId, Transform.Translation(0, -2, 0) * old.Xform);
            plain.Objects.Delete(wall);
            plain.Objects.AddInstanceObject(moved, attributes);
            item = plain.Objects.FindId(door);
            old = (InstanceReferenceGeometry)item.Geometry;
            attributes = item.Attributes.Duplicate();
            attributes.ObjectId = copy;
            plain.Objects.AddInstanceObject(
                new InstanceReferenceGeometry(old.ParentIdefId, Transform.Translation(0, 5, 0) * old.Xform), attributes);
            Assert.That(plain.Write(changed, 8), Is.True);
        }
        Open(changed);
        Assert.That(Box(wall).Center.Y, Is.EqualTo(-2).Within(1e-5));
        Assert.That(Exists(copy), Is.True);
        Assert.That(Host(copy), Is.Null);
    }

    [Test]
    public void ChangingTheUnitKeepsTheRealSize()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(1, 0);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, true));
        AssertRight();
        Assert.That(Box(wall).Max.X, Is.EqualTo(4000).Within(0.01));
        OneAction(() => Type("_-Wall 4000,0 4000,3000 _Enter _Enter"));
    }
}