using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Curtain walls in files, in other units, and going along with their level.</summary>
public sealed class CurtainWallSharingTests : CurtainWallsTest
{
    private static readonly CurtainWallStyle Wide =
        new("Wide", 4, 2, 3.5, 0, 0.06, 0.15, 0.05, 0.15, true, false, 0.02, 0.03, 0, CurtainWallStyle.Mullions);

    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("curtain-walls.3dm");
        Edit(Edits.AddStyle(Wide, ObjectKind.CurtainWall));
        Guid wall = Curtain("0,0", "6,0", "_Style=Wide _Alignment=Left");
        Curtain("6,0", "6,4", "_Style=Wide _Alignment=Left");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Assert.That(StyleNames(ObjectKind.CurtainWall), Is.EqualTo(new[] { Glass, Spandrels, "Wide" }));
        Activate("Top");
        Select(wall);
        OneAction(() => Type("_DragWallDoorPoint _StartPoint 1,0"));
        Select(wall);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void AFileFromBeforeCurtainWallsOpensAndTakesThem()
    {
        string file = File("before-curtain-walls.3dm");
        Wall(0, 0, 4, 0);
        OnRhino.Do(() => Doc.Strings.Delete("CurvaLite", "CurtainWallStyles"));
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(OnRhino.Get(() => (Doc.Modified, Doc.Strings.GetValue("CurvaLite", "CurtainWallStyles"))), Is.EqualTo((false, (string?)null)));
        OneAction(() => Curtain("0,5", "6,5"));
    }

    [Test]
    public void WithoutCurvaLiteACurtainWallIsAnOrdinaryBlock()
    {
        string file = File("plain-curtain-wall.3dm");
        Guid wall = Curtain("0,0", "6,0");
        double volume = Volume(wall);
        Type($"_-Save {file} _Enter");
        // This reads the file with Rhino's file library, where no plug-in takes part.
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(wall).Geometry;
        Brep[] solids = [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds()
            .Select(i => plain.Objects.FindId(i).Geometry).OfType<Brep>()];
        Assert.That(solids, Has.Length.EqualTo(30));
        Assert.That(solids.All(s => s.IsSolid && s.IsValid), Is.True);
        Assert.That(solids.Sum(s => s.GetVolume()), Is.EqualTo(volume).Within(1e-6));
    }

    [TestCase(UnitSystem.Meters, TestName = "CurtainWallsCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "CurtainWallsInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"curtain-walls{unit}.3dm");
        Edit(Edits.AddStyle(Wide, ObjectKind.CurtainWall), Edits.AddStyle(Wide with { Name = "Not used" }, ObjectKind.CurtainWall));
        Guid wall = Curtain("0,0", "6,0", "_Style=Wide");
        double volume = Volume(wall);
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Volume(wall) / Math.Pow(scale, 3), Is.EqualTo(volume).Within(1e-6));
        Assert.That(StyleNames(ObjectKind.CurtainWall), Is.EqualTo(new[] { Glass, Spandrels, "Wide" }), "only the style that came with a curtain wall");
        Select(wall);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Ids(ObjectKind.CurtainWall), Has.Length.EqualTo(2));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled)
    {
        Guid wall = Curtain("0,0", "6,0", "_Height=4 _AlignmentOffset=0.1");
        double before = Volume(wall);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        Assert.That(Volume(wall) / (isScaled ? 1e9 : 1), Is.EqualTo(before).Within(1e-6));
        Assert.That(Box(wall).Max.Z, Is.EqualTo(isScaled ? 4000 : 4).Within(isScaled ? 1e-2 : 1e-5));
        Select(wall);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void ACurtainWallCanBeDrawnInMillimetres()
    {
        NewModel(UnitSystem.Millimeters);
        Guid wall = Curtain("0,0", "6000,0", "_Height=4000 _AlignmentOffset=\"10 cm\"");
        Assert.That((Number(wall, "height"), Number(wall, "alignment_offset")), Is.EqualTo((4, 0.1)).Using<double>((a, b) => Math.Abs(a - b) < 1e-9 ? 0 : 1));
        AssertBox(wall, new(0, -1, 0), new(6000, 201, 4000), 1e-2);
        Assert.That(PanelTests.Shown(ObjectKind.CurtainWall, [wall], "length"), Is.EqualTo("6000.000 mm"));
    }

    [Test]
    public void ACurtainWallGoesAlongWithItsLevel()
    {
        Guid upper = AddLevel(3);
        Guid high = Curtain("0,0", "3,0", "_Elevation=3"), free = Curtain("0,5", "3,5", "_Elevation=3 _LinkToLevel=No"), low = Curtain("0,9", "3,9");
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.5)));
        AssertRight();
        Assert.That(new[] { high, free, low }.Select(s => Number(s, "elevation")), Is.EqualTo(new[] { 3.5, 3, 0 }).Within(1e-9));
        // The one below reached the level that moved, so it still does.
        Assert.That(Box(low).Max.Z, Is.EqualTo(3.5).Within(1e-5));
        Type("_Undo");
        AssertRight();
        Assert.That((Number(high, "elevation"), Box(low).Max.Z), Is.EqualTo((3.0, 3.0)).Using<double>((a, b) => Math.Abs(a - b) < 1e-5 ? 0 : 1));
    }
}
