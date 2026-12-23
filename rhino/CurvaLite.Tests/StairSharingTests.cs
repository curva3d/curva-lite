using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Stairs in files, in other units, and going along with their level.</summary>
public sealed class StairSharingTests : StairsTest
{
    private static readonly StairStyle Thin = new("Thin", 0.1, true, false, true);

    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("stairs.3dm");
        Edit(Edits.AddStyle(Thin, ObjectKind.Stair));
        Guid stair = TwoFlights("_Style=Thin _Alignment=Left");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Assert.That(StyleNames(ObjectKind.Stair), Is.EqualTo(new[] { StairStyleName, "Thin" }));
        Activate("Top");
        Select(stair);
        OneAction(() => Type("_MoveObjectPoint _StairEnd 3.5,3"));
        Select(stair);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void AFileFromBeforeStairsOpensAndTakesThem()
    {
        string file = File("before-stairs.3dm");
        Wall(0, 0, 4, 0);
        OnRhino.Do(() => Doc.Strings.Delete("CurvaLite", "StairStyles"));
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(OnRhino.Get(() => (Doc.Modified, Doc.Strings.GetValue("CurvaLite", "StairStyles"))), Is.EqualTo((false, (string?)null)));
        OneAction(() => TwoFlights());
    }

    [Test]
    public void WithoutCurvaLiteAStairIsAnOrdinaryBlock()
    {
        string file = File("plain-stair.3dm");
        Guid stair = ThreeFlights();
        double volume = Volume(stair);
        Type($"_-Save {file} _Enter");
        // This reads the file with Rhino's file library, where no plug-in takes part.
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(stair).Geometry;
        Brep solid = plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds()
            .Select(i => plain.Objects.FindId(i).Geometry).OfType<Brep>().Single();
        Assert.That(solid.IsSolid && solid.IsValid, Is.True);
        Assert.That(solid.GetVolume(), Is.EqualTo(volume).Within(1e-6));
    }

    [TestCase(UnitSystem.Meters, TestName = "StairsCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "StairsInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"stairs{unit}.3dm");
        Edit(Edits.AddStyle(Thin, ObjectKind.Stair), Edits.AddStyle(Thin with { Name = "Not used" }, ObjectKind.Stair));
        Guid stair = TwoFlights("_Style=Thin");
        double volume = Volume(stair);
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Volume(stair) / Math.Pow(scale, 3), Is.EqualTo(volume).Within(1e-6));
        Assert.That(StyleNames(ObjectKind.Stair), Is.EqualTo(new[] { StairStyleName, "Thin" }), "only the style that came with a stair");
        Select(stair);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Ids(ObjectKind.Stair), Has.Length.EqualTo(2));
    }

    [TestCase(true, 1)]
    [TestCase(false, 1000)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled, double factor)
    {
        Guid stair = TwoFlights("_Width=1.2");
        double before = Volume(stair);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        Assert.That(Volume(stair) / (isScaled ? 1e9 : 1), Is.EqualTo(before).Within(1e-6));
        Assert.That((Facts(stair).Steps, Facts(stair).Riser * factor), Is.EqualTo((15, Riser)).Using<double>((a, b) => Math.Abs(a - b) < 1e-9 ? 0 : 1));
        Select(stair);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void AStairCanBeDrawnInMillimetres()
    {
        NewModel(UnitSystem.Millimeters);
        Guid stair = Make("_-Stair _Width=1200 _Tread=\"30 cm\" 0,0 2500,0 2500,9000 _Enter", ObjectKind.Stair);
        Assert.That((Number(stair, "width"), Number(stair, "tread")), Is.EqualTo((1.2, 0.3)).Using<double>((a, b) => Math.Abs(a - b) < 1e-9 ? 0 : 1));
        Assert.That(Box(stair).Max.Z, Is.EqualTo(3000 - (3000.0 / Facts(stair).Steps)).Within(1e-3));
        Assert.That(PanelTests.Shown(ObjectKind.Stair, [stair], "riser"), Is.EqualTo("200.000 mm"));
    }

    [Test]
    public void AStairGoesAlongWithItsLevelAndStaysAsHighAsTheNext()
    {
        Guid upper = AddLevel(3);
        Guid low = OneFlight(), free = Make($"_-Stair {Calculated} _LinkToLevel=No 0,5 9,5 _Enter", ObjectKind.Stair), high = Make($"_-Stair {Calculated} _Elevation=3 0,9 9,9 _Enter", ObjectKind.Stair);
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.4)));
        AssertRight();
        Assert.That(new[] { low, free, high }.Select(s => (Number(s, "elevation"), Number(s, "height"))), Is.EqualTo(new[] { (0, 3.4), (0, 3.0), (3.4, 3.0) }));
        Assert.That(Facts(low).Steps, Is.EqualTo(15));
        Type("_Undo");
        AssertRight();
        Assert.That(Number(low, "height"), Is.EqualTo(3));
    }
}
