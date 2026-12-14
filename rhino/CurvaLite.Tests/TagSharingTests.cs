using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Tags in files, in other units, and going along with their level.</summary>
public sealed class TagSharingTests : TagsTest
{
    [Test]
    public void AfterSavingAndOpeningATagStillBelongsToItsObject()
    {
        string file = File("tags.3dm");
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        Edit(Edits.ChangeStyle(Starting, TagStyleNamed(Starting) with { Frame = "hexagon" }, ObjectKind.Tag));
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Activate("Top");
        Point3d old = At(tag);
        Select(wall);
        OneAction(() => Type("_Move 0,0 1,2"));
        Assert.That(At(tag).DistanceTo(old + new Vector3d(1, 2, 0)), Is.LessThan(1e-6));
        OneAction(() => Mark(door, "D5"));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D5" }));
        Select(wall, door, tag);
        OneAction(() => Type("_Copy 0,0 0,9 _Enter"));
        Guid copy = Ids(ObjectKind.Tag).Except([tag]).Single();
        Assert.That(Record(copy).Host(), Is.EqualTo(Ids(ObjectKind.Door).Except([door]).Single()));
        Select(door);
        OneAction(() => Type("_Delete"));
        Assert.That((Exists(tag), Exists(copy)), Is.EqualTo((false, true)));
    }

    [Test]
    public void WithoutCurvaLiteATagIsAnOrdinaryBlock()
    {
        string file = File("plain-tag.3dm");
        Guid tag = TaggedDoor().Tag;
        Type($"_-Save {file} _Enter");
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(tag).Geometry;
        File3dmObject[] parts = [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(i => plain.Objects.FindId(i))];
        Assert.That(parts.Select(p => p.Attributes.Name).Distinct(), Is.EquivalentTo(new[] { "Text", "Frame" }));
        Assert.That(parts.Count(p => p.Geometry is Hatch), Is.EqualTo(2), "two letters");
    }

    [TestCase(UnitSystem.Meters, TestName = "TagsCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "TagsInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"tags{unit}.3dm");
        (Guid wall, _, Guid tag) = TaggedDoor();
        Edit(Edits.AddStyle(TagStyleNamed(Starting).Named("Own"), ObjectKind.Tag));
        SetTag(tag, "style", "Own");
        (Point3d old, double size) = (At(tag), Box(tag).Diagonal.Y);
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(At(tag).DistanceTo(old * scale), Is.LessThan(1e-6 * scale));
        Assert.That(Box(tag).Diagonal.Y, Is.EqualTo(size * scale).Within(1e-4 * scale));
        Assert.That(StyleNames(ObjectKind.Tag), Is.EqualTo(new[] { Starting, "Own" }));
        Select(wall);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        Assert.That(At(tag).DistanceTo((old + Vector3d.XAxis) * scale), Is.LessThan(1e-6 * scale));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled)
    {
        (Guid wall, _, Guid tag) = TaggedDoor();
        (Point3d old, double size) = (At(tag), Box(tag).Diagonal.Y);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        double scale = isScaled ? 1000 : 1;
        Assert.That(At(tag).DistanceTo(old * scale), Is.LessThan(1e-6 * scale));
        Assert.That(Box(tag).Diagonal.Y, Is.EqualTo(size * scale).Within(1e-3 * scale));
        Select(wall);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        Assert.That(At(tag).DistanceTo((old + Vector3d.XAxis) * scale), Is.LessThan(1e-6 * scale));
    }

    [Test]
    public void ATagGoesAlongWithTheLevelOfItsObject()
    {
        Guid upper = AddLevel(3);
        Guid wall = Make("_-Wall _Elevation=3 0,0 6,0 _Enter _Enter", ObjectKind.Wall);
        Guid tag = Tag(wall);
        Assert.That(At(tag).Z, Is.EqualTo(3).Within(1e-9));
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.5)));
        AssertRight();
        Assert.That(At(tag).Z, Is.EqualTo(3.5).Within(1e-9));
    }
}
