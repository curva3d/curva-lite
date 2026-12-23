using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Spaces in files, in other units, and going along with their level.</summary>
public sealed class SpaceSharingTests : SpacesTest
{
    private void Change(string style, Func<SpaceStyle, SpaceStyle> next) => Edit(Edits.ChangeStyle(style, next(StyleNamed(style)), ObjectKind.Space));

    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("spaces.3dm");
        Walls(0, 0, 6, 4);
        Change(Lined, s => s with { Text = "%<tag>%" });
        Guid space = Space(2, 2, "_Style=Room_with_lines");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Activate("Top");
        Select(space);
        OneAction(() => Type("_MoveObjectPoint _SpaceLabel 1,1"));
        OneAction(() => PanelTests.Change(ObjectKind.Space, [space], "tag", "7"));
    }

    [Test]
    public void WithoutCurvaLiteASpaceIsAnOrdinaryBlock()
    {
        string file = File("plain-space.3dm");
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        Type($"_-Save {file} _Enter");
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(space).Geometry;
        File3dmObject[] parts = [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(i => plain.Objects.FindId(i))];
        Assert.That(parts.Select(p => p.Geometry), Is.All.InstanceOf<Hatch>());
        Assert.That(parts.Select(p => p.Attributes.Name).Distinct(), Is.EquivalentTo(new[] { "Hatch", "Label" }));
    }

    [TestCase(UnitSystem.Meters, TestName = "SpacesCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "SpacesInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"spaces{unit}.3dm");
        Walls(0, 0, 6, 4);
        Edit(Edits.AddStyle(StyleNamed(Room).Named("Hall"), ObjectKind.Space), Edits.AddStyle(StyleNamed(Room).Named("Not used"), ObjectKind.Space));
        Guid space = Space(2, 2, "_Style=Hall");
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Area(space), Is.EqualTo(SixByFour).Within(1e-6));
        Assert.That(Box(space).Diagonal.X, Is.EqualTo(5.7 * scale).Within(0.02 * scale));
        Assert.That(StyleNames(ObjectKind.Space), Is.EqualTo(new[] { Start, "Hall" }));
        Select(space);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled)
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        Assert.That(Area(space), Is.EqualTo(isScaled ? SixByFour : SixByFour * 1e-6).Within(1e-9));
        Assert.That(Box(space).Diagonal.X, Is.EqualTo(isScaled ? 5700 : 5.7).Within(isScaled ? 1 : 0.02));
        Assert.That(Label(space), Is.EqualTo(new[] { "New space", isScaled ? "21.09 m²" : "0 m²" }));
        Select(space);
        OneAction(() => Type(isScaled ? "_Move 0,0 1000,0" : "_Move 0,0 1,0"));
    }

    [Test]
    public void ASpaceGoesAlongWithItsLevel()
    {
        Guid upper = AddLevel(3);
        Guid[] curves = [.. new[] { 0, 10 }.Select(x => OnRhino.Get(() => Doc.Objects.AddRectangle(new Rectangle3d(new Plane(new Point3d(x, 0, 3), Vector3d.ZAxis), 2, 2))))];
        Guid high = Make($"_-Space _FromCurves _SelID {curves[0]} _Enter _Enter", ObjectKind.Space);
        Guid free = Make($"_-Space _LinkToLevel=_No _FromCurves _SelID {curves[1]} _Enter _Enter", ObjectKind.Space);
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.5)));
        AssertRight();
        Assert.That(new[] { high, free }.Select(s => Number(s, "elevation")), Is.EqualTo(new[] { 3.5, 3 }).Within(1e-9));
    }
}
