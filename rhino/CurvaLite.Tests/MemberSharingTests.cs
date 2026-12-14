using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Columns and beams in files, in other units, and going along with their level.</summary>
public sealed class MemberSharingTests : MembersTest
{
    private static readonly ProfileStyle Round = new(
        "column", "Round", new Profile("circle", 0.4, 0.4, 0.008, 0.012, 0.008), "reinforced_concrete", 2.5);

    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("members.3dm");
        Edit(Edits.AddStyle(Round, ObjectKind.Column));
        Guid column = Column(0, 0, "_Style=Round");
        Guid beam = Beam("0,0,3", "4,1,5", "_Rotation=15");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Assert.That(StyleNames(ObjectKind.Column), Is.EqualTo(new[] { ColumnStyle, "Round" }));
        Select(beam);
        OneAction(() => Type("_Move 0,0 1,0"));
        Select(column);
        OneAction(() => Type("_DragWallDoorPoint _ColumnTop 0,0,4"));
        Assert.That(Volume(column), Is.EqualTo(Math.PI * 0.04 * 4).Within(1e-4));
    }

    [Test]
    public void AFileFromBeforeColumnsAndBeamsOpensAndTakesThem()
    {
        string file = File("before-members.3dm");
        Wall(0, 0, 4, 0);
        Slab(0, 0, 4, 3);
        OnRhino.Do(() =>
        {
            Doc.Strings.Delete("CurvaLite", "ColumnStyles");
            Doc.Strings.Delete("CurvaLite", "BeamStyles");
        });
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(OnRhino.Get(() => (Doc.Modified, Doc.Strings.GetValue("CurvaLite", "ColumnStyles"))), Is.EqualTo((false, (string?)null)));
        OneAction(() => Column(0, 0));
        OneAction(() => Beam("0,0,3", "4,0,3"));
    }

    [Test]
    public void WithoutCurvaLiteTheyAreOrdinaryBlocks()
    {
        string file = File("plain-members.3dm");
        Guid beam = Beam("0,0,3", "4,0,6");
        Type($"_-Save {file} _Enter");
        // This reads the file with Rhino's file library, where no plug-in takes part.
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(beam).Geometry;
        Brep solid = plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds()
            .Select(i => plain.Objects.FindId(i).Geometry).OfType<Brep>().Single();
        Assert.That(solid.IsSolid && solid.IsValid, Is.True);
        Assert.That(solid.GetVolume(), Is.EqualTo(0.125 * 5).Within(1e-6));
    }

    [TestCase(UnitSystem.Meters, TestName = "ColumnsAndBeamsCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "ColumnsAndBeamsInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"members{unit}.3dm");
        Edit(Edits.AddStyle(Round, ObjectKind.Column), Edits.AddStyle(Round with { Name = "Not used" }, ObjectKind.Column));
        Guid column = Column(0, 0, "_Style=Round"), beam = Beam("0,0,3", "4,0,6");
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Volume(beam) / Math.Pow(scale, 3), Is.EqualTo(0.125 * 5).Within(1e-5));
        Assert.That(Volume(column) / Math.Pow(scale, 3), Is.EqualTo(Math.PI * 0.04 * 2.5).Within(1e-4));
        Assert.That(StyleNames(ObjectKind.Column), Is.EqualTo(new[] { ColumnStyle, "Round" }), "only the style that came with a column");
        Select(column, beam);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That((Ids(ObjectKind.Column).Length, Ids(ObjectKind.Beam).Length), Is.EqualTo((2, 2)));
    }

    [TestCase(true, 1)]
    [TestCase(false, 1000)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled, double factor)
    {
        Guid column = Column(0, 0), beam = Beam("0,0,3", "4,0,6", "_Width=0.2");
        double[] before = [Volume(column), Volume(beam)];
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        double volumes = isScaled ? 1e9 : 1;
        Assert.That(Volume(column) / volumes, Is.EqualTo(before[0]).Within(1e-6));
        Assert.That(Volume(beam) / volumes, Is.EqualTo(before[1]).Within(1e-6));
        Assert.That(Known(beam).Length, Is.EqualTo(5 / factor).Within(1e-9));
        Select(column, beam);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void TheyGoAlongWithTheirLevel()
    {
        Guid upper = AddLevel(3);
        Guid column = Column(0, 0, "_Elevation=3"), beam = Beam("0,0,3", "4,0,5"), free = Beam("0,9,3", "4,9,3");
        Change(free, "link_to_level", false);
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.5)));
        AssertRight();
        Assert.That(new[] { column, beam, free }.Select(m => Known(m).MemberEnds![0][2]), Is.EqualTo(new[] { 3.5, 3.5, 3 }).Within(1e-9));
        Assert.That(Known(beam).MemberEnds![1][2], Is.EqualTo(5.5).Within(1e-9));
    }
}
