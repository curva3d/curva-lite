using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Railings in files, in other units, and going along with their level.</summary>
public sealed class RailingSharingTests : RailingsTest
{
    private static readonly RailingStyle High = new("High", 1.2, null, 1, 0.04, RailingStyle.Bars, 0.1, 0.012, 0.1);

    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("railings.3dm");
        Edit(Edits.AddStyle(High, ObjectKind.Railing));
        Guid railing = Railing("0,0 3,0 3,2,1", "_Style=High _Alignment=Left");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Assert.That(StyleNames(ObjectKind.Railing), Is.EqualTo(new[] { BalusterStyle, BarStyle, "High" }));
        Activate("Top");
        Select(railing);
        OneAction(() => Type("_DragWallDoorPoint _Point2 3.5,0"));
        Select(railing);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void AFileFromBeforeRailingsOpensAndTakesThem()
    {
        string file = File("before-railings.3dm");
        Wall(0, 0, 4, 0);
        OnRhino.Do(() => Doc.Strings.Delete("CurvaLite", "RailingStyles"));
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(OnRhino.Get(() => (Doc.Modified, Doc.Strings.GetValue("CurvaLite", "RailingStyles"))), Is.EqualTo((false, (string?)null)));
        OneAction(() => Railing(Corner));
    }

    [Test]
    public void WithoutCurvaLiteARailingIsAnOrdinaryBlock()
    {
        string file = File("plain-railing.3dm");
        Guid railing = Railing(Corner);
        double volume = Volume(railing);
        Type($"_-Save {file} _Enter");
        // This reads the file with Rhino's file library, where no plug-in takes part.
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(railing).Geometry;
        Brep[] solids = [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds()
            .Select(i => plain.Objects.FindId(i).Geometry).OfType<Brep>()];
        Assert.That(solids, Has.Length.EqualTo(52));
        Assert.That(solids.All(s => s.IsSolid && s.IsValid), Is.True);
        Assert.That(solids.Sum(s => s.GetVolume()), Is.EqualTo(volume).Within(1e-6));
    }

    [TestCase(UnitSystem.Meters, TestName = "RailingsCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "RailingsInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"railings{unit}.3dm");
        Edit(Edits.AddStyle(High, ObjectKind.Railing), Edits.AddStyle(High with { Name = "Not used" }, ObjectKind.Railing));
        Guid railing = Railing(Corner, "_Style=High");
        double volume = Volume(railing);
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Volume(railing) / Math.Pow(scale, 3), Is.EqualTo(volume).Within(1e-6));
        Assert.That(StyleNames(ObjectKind.Railing), Is.EqualTo(new[] { BalusterStyle, BarStyle, "High" }), "only the style that came with a railing");
        Select(railing);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Ids(ObjectKind.Railing), Has.Length.EqualTo(2));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled)
    {
        Guid railing = Railing(Corner, "_Height=1.1 _AlignmentOffset=0.1");
        double before = Volume(railing);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        Assert.That(Volume(railing) / (isScaled ? 1e9 : 1), Is.EqualTo(before).Within(1e-6));
        Assert.That(Box(railing).Max.Z, Is.EqualTo(isScaled ? 1100 : 1.1).Within(isScaled ? 1e-2 : 1e-5));
        Select(railing);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void ARailingCanBeDrawnInMillimetres()
    {
        NewModel(UnitSystem.Millimeters);
        Guid railing = Railing("0,0 3000,0 3000,2000", "_Height=1100 _AlignmentOffset=\"10 cm\"");
        Assert.That((Number(railing, "height"), Number(railing, "alignment_offset")), Is.EqualTo((1.1, 0.1)).Using<double>((a, b) => Math.Abs(a - b) < 1e-9 ? 0 : 1));
        Assert.That((Posts(railing).Length, Infill(railing).Length), Is.EqualTo((6, 25 + 17)), "both stretches are 100 mm shorter");
        Assert.That(PanelTests.Shown(ObjectKind.Railing, [railing], "length"), Is.EqualTo("5000.000 mm"));
    }

    [Test]
    public void ARailingGoesAlongWithItsLevel()
    {
        Guid upper = AddLevel(3);
        Guid high = Railing("0,0,3 3,0,3.5"), free = Railing("0,5,3 3,5,3", "_LinkToLevel=No"), low = Railing("0,9 3,9");
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.4)));
        AssertRight();
        Assert.That(new[] { high, free, low }.Select(s => Number(s, "elevation")), Is.EqualTo(new[] { 3.4, 3, 0 }).Within(1e-9));
        Assert.That(Path(high)[1].Z, Is.EqualTo(3.9).Within(1e-4));
        Type("_Undo");
        AssertRight();
        Assert.That(Number(high, "elevation"), Is.EqualTo(3).Within(1e-9));
    }
}
