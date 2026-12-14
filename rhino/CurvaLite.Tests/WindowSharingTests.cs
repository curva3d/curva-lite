using System.Text.Json.Nodes;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Windows in files, in other units, and going along with their level.</summary>
public sealed class WindowSharingTests : WindowsTest
{
    private void AddWide() =>
        Edit(Edits.AddStyle(Starting(TwoLeaves) with { Name = "Wide", Width = 2 }, ObjectKind.Window));

    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("windows.3dm");
        AddWide();
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(2, 0, "_Style=Wide");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Select(window);
        OneAction(() => Type("_Move 0,0 1,0"));
        AssertVolume(wall, (6 * 0.3 * 2.7) - (2 * 1.35 * 0.3));
    }

    [Test]
    public void AFileFromBeforeWindowsOpensAndTakesThem()
    {
        string file = File("before-windows.3dm");
        Wall(0, 0, 4, 0);
        OnRhino.Do(() => Doc.Strings.Delete("CurvaLite", "WindowStyles"));
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(OnRhino.Get(() => (Doc.Modified, Doc.Strings.GetValue("CurvaLite", "WindowStyles"))), Is.EqualTo((false, (string?)null)));
        OneAction(() => Window(2, 0));
    }

    /// <summary>A version without windows must not take one for a door, which it would make anew as a door.</summary>
    [Test]
    public void WithoutCurvaLiteItIsAnOrdinaryBlockWithARecordOfItsOwn()
    {
        string file = File("plain-window.3dm");
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0);
        Type($"_-Save {file} _Enter");
        // This reads the file with Rhino's file library, where no plug-in takes part.
        using File3dm plain = File3dm.Read(file);
        File3dmObject item = plain.Objects.FindId(window);
        Assert.That(item.Attributes.GetUserString("CurvaLiteDoor"), Is.Null.Or.Empty);
        Assert.That(JsonNode.Parse(item.Attributes.GetUserString("CurvaLiteWindow"))!["kind"]!.GetValue<string>(), Is.EqualTo("window"));
        Brep[] solids = [.. plain.AllInstanceDefinitions.FindId(((InstanceReferenceGeometry)item.Geometry).ParentIdefId).GetObjectIds()
            .Select(i => plain.Objects.FindId(i).Geometry).Cast<Brep>()];
        Assert.That(solids, Is.Not.Empty.And.All.Matches<Brep>(b => b.IsSolid && b.IsValid));
    }

    [TestCase(UnitSystem.Meters, TestName = "WindowsCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "WindowsInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"windows{unit}.3dm");
        AddWide();
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(2, 0, "_Style=Wide");
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        double hole = 2 * 1.35 * 0.3, whole = 6 * 0.3 * 2.7;
        Assert.That(Volume(wall) / Math.Pow(scale, 3), Is.EqualTo(whole - hole).Within(1e-5));
        Assert.That(StyleNames(ObjectKind.Window), Is.EqualTo(new[] { OneLeaf, TwoLeaves, FixedPane, "Wide" }));
        Select(window);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        Assert.That(Volume(wall) / Math.Pow(scale, 3), Is.EqualTo(whole - hole).Within(1e-5));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled)
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(2, 0);
        BoundingBox before = Frame(window);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        double sizes = isScaled ? 1000 : 1;
        Assert.That(Frame(window).Diagonal.X / sizes, Is.EqualTo(before.Diagonal.X).Within(1e-6));
        Assert.That(Frame(window).Diagonal.Z / sizes, Is.EqualTo(before.Diagonal.Z).Within(1e-6));
        Select(window);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void AWindowGoesAlongWithItsLevel()
    {
        Guid upper = AddLevel(3);
        Type("_-Wall _Elevation=3 0,0 4,0 _Enter _Enter");
        Guid window = Window(2, 0);
        Assert.That(Frame(window).Min.Z, Is.EqualTo(3.9 + Joint).Within(1e-6));
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.5)));
        AssertRight();
        Assert.That(Frame(window).Min.Z, Is.EqualTo(4.4 + Joint).Within(1e-6));
    }
}
