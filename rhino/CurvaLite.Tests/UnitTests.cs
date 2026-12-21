using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>Changing the unit of a file: with the model, or keeping its numbers.</summary>
public sealed class UnitTests : RhinoTest
{
    private const string TooLarge = "keeps its last shape";

    private static string File(string name) =>
        Path.Combine(Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    /// <summary>Change the unit as Rhino's document properties do, and give back what Rhino said.</summary>
    private static string ChangeUnit(UnitSystem unit, bool scale)
    {
        OnRhino.Do(() =>
        {
            RhinoApp.ClearCommandHistoryWindow();
            Doc.AdjustModelUnitSystem(unit, scale);
        });
        OnRhino.WaitUntilIdle();
        string said = OnRhino.Get(() => RhinoApp.CommandHistoryWindowText);
        AssertRight();
        return said;
    }

    private static double Metres(Guid wall) => OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.Length);

    /// <summary>A wall of 9000 in millimetres, with a corner and a door.</summary>
    private (Guid Wall, Guid Door) MakePlan()
    {
        NewModel(UnitSystem.Millimeters);
        Guid wall = Wall(0, 0, 9000, 0);
        Wall(9000, 0, 9000, 3000);
        return (wall, Door(2000, 0));
    }

    [Test]
    public void WhenTheModelIsScaledTheRealSizesStay()
    {
        (Guid wall, Guid door) = MakePlan();
        double size = Volume(wall);
        string said = ChangeUnit(UnitSystem.Meters, true);
        Assert.That(said, Does.Not.Contain(TooLarge));
        Assert.That(Metres(wall), Is.EqualTo(9).Within(1e-9));
        Assert.That(Box(wall).Max.DistanceTo(new Point3d(9.15, 0.15, 2.7)), Is.LessThan(1e-5));
        Assert.That(Volume(wall), Is.EqualTo(size / 1e9).Within(1e-5));
        Select(door);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void WhenTheModelIsNotScaledTheNumbersStay()
    {
        (Guid wall, Guid door) = MakePlan();
        string before = State();
        string said = ChangeUnit(UnitSystem.Meters, false);
        // Not one block, shape or opening is different.
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(Metres(wall), Is.EqualTo(9000).Within(1e-6));
        Assert.That(Box(wall).Max.DistanceTo(new Point3d(9150, 150, 2700)), Is.LessThan(0.01));
        Assert.That(said, Does.Contain(TooLarge).And.Contain("must be between 400 mm and 1400 mm"));
        Assert.That(Host(door), Is.EqualTo(wall));
    }

    [TestCase("_Yes", 9)]
    [TestCase("_No", 9000)]
    public void RhinosOwnCommandDoesTheSame(string scale, double metres)
    {
        (Guid wall, Guid door) = MakePlan();
        Type($"_-DocumentProperties _Units _ModelUnits _UnitSystem _Meters _Enter _Enter {scale} _Enter");
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => Doc.ModelUnitSystem), Is.EqualTo(UnitSystem.Meters), History);
        AssertRight();
        Assert.That(Metres(wall), Is.EqualTo(metres).Within(metres * 1e-9), History);
        Assert.That(Host(door), Is.EqualTo(wall));
    }

    [Test]
    public void UndoAfterScalingTheModelDamagesNothing()
    {
        (Guid wall, _) = MakePlan();
        ChangeUnit(UnitSystem.Meters, true);
        string scaled = State();
        // Rhino forgets every earlier step when it scales a model to another unit.
        Type("_Undo");
        AssertRight();
        Assert.That(State(), Is.EqualTo(scaled));
        Type("_Redo");
        AssertRight();
        Assert.That(Metres(wall), Is.EqualTo(9).Within(1e-9));
    }

    /// <summary>A solid added to a wall in a metre file has the same numbers after the unit changed, with or without scaling, and when the wall is edited.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void ASolidOfAWallKeepsItsSizeWhenTheUnitChangesAndTheWallIsEdited(bool scale)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid box = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromBox(new BoundingBox(1, -1, 0, 2, 1, 3))));
        OneAction(() => Type($"_-AddSolids _SelID {wall} _Enter _SelID {box} _Enter"));
        AssertBox(wall, new Point3d(0, -1, 0), new Point3d(4, 1, 3));
        ChangeUnit(UnitSystem.Millimeters, scale);
        double f = scale ? 1000 : 1;
        AssertBox(wall, new Point3d(0, -1 * f, 0), new Point3d(4 * f, 1 * f, 3 * f));
        Select(wall);
        OneAction(() => Type($"_Move 0,0 0,{0.5 * f}"));
        AssertBox(wall, new Point3d(0, -0.5 * f, 0), new Point3d(4 * f, 1.5 * f, 3 * f));
        // A change of the shape of the wall makes it again, with the solid in it.
        OneAction(() => PanelTests.Change(ObjectKind.Wall, [wall], "height", (4 * f).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        AssertBox(wall, new Point3d(0, -0.5 * f, 0), new Point3d(4 * f, 1.5 * f, 4 * f));
    }

    [Test]
    public void WhatKeptItsNumbersCanStillBeEdited()
    {
        (Guid wall, Guid door) = MakePlan();
        ChangeUnit(UnitSystem.Meters, false);
        double size = Volume(wall);
        Select(door);
        OneAction(() => Type("_Move 0,0 1000,0"));
        Assert.That(Volume(wall), Is.EqualTo(size).Within(size * 1e-8), "the opening moved along");
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,-500"));
        Assert.That(Box(wall).Max.Z, Is.EqualTo(2700).Within(0.01));
        Select(wall, door);
        OneAction(() => Type("_Copy 0,0 0,-9000 _Enter"));
        Assert.That(Ids(ObjectKind.Door).Select(Host).Distinct().Count(), Is.EqualTo(2));
        Assert.That(Ids(ObjectKind.Door).Select(Volume).Distinct().Count(), Is.EqualTo(1));
        // A new wall has the real size of its style.
        Guid made = Make("_-Wall 0,20000 10,20000 _Enter _Enter", ObjectKind.Wall);
        Assert.That(Box(made).Max.Z, Is.EqualTo(2.7).Within(1e-5));
        Select(wall);
        OneAction(() => Type("_Explode"));
    }

    [Test]
    public void ADoorThatIsTooLargeIsNeverLost()
    {
        (Guid wall, Guid door) = MakePlan();
        ChangeUnit(UnitSystem.Meters, false);
        string before = Shapes();
        // A new size has to be one that a door can have.
        OnRhino.Do(() => Assert.That(
            new Action(() => Models.Find(Doc)!.EditAsAction("Width", Core.Edits.Change(ObjectKind.Door, [door], "width", 900))),
            Throws.TypeOf<Core.CoreException>()));
        AssertRight();
        Assert.That(Shapes(), Is.EqualTo(before));
        Select(door);
        Type("_Scale 2000,0 2");
        AssertRight();
        Assert.That(Shapes(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("must be between"));
        // Other settings can be changed.
        OneAction(() => OnRhino.Do(() =>
            Models.Find(Doc)!.EditAsAction("Elevation", Core.Edits.Change(ObjectKind.Door, [door], "elevation", 100))));
        Assert.That(Box(door).Min.Z, Is.EqualTo(99).Within(0.01));
        Assert.That(Host(door), Is.EqualTo(wall));
        Assert.That(Setting(door, "width")!.GetValue<double>(), Is.EqualTo(700).Within(1e-9));
    }

    [Test]
    public void UndoStillWorksPastTheChangeOfUnit()
    {
        (Guid wall, Guid door) = MakePlan();
        string first = State();
        Select(door);
        Type("_Move 0,0 1000,0");
        string second = State();
        ChangeUnit(UnitSystem.Meters, false);
        Type("_Undo");
        AssertRight();
        Assert.That(State(), Is.EqualTo(first));
        Type("_Redo");
        AssertRight();
        Assert.That(State(), Is.EqualTo(second));
        Assert.That(Metres(wall), Is.EqualTo(9000).Within(1e-6));
        Type("_Undo");
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,100"));
    }

    [TestCase(false, false, 9)]
    [TestCase(false, true, 9000)]
    [TestCase(true, false, 0.009)]
    public void ThereAndBackAgain(bool firstScaled, bool secondScaled, double metres)
    {
        (Guid wall, Guid door) = MakePlan();
        ChangeUnit(UnitSystem.Meters, firstScaled);
        ChangeUnit(UnitSystem.Millimeters, secondScaled);
        Assert.That(Metres(wall), Is.EqualTo(metres).Within(metres * 1e-9));
        Assert.That(Box(wall).Max.X, Is.EqualTo(metres * 1000 * 9150 / 9000).Within(metres * 1e-2));
        Select(door);
        OneAction(() => Type($"_Move 0,0 {Text(metres * 100)},0"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AFileWithoutAUnitKeepsItsObjects(bool scale)
    {
        (Guid wall, Guid door) = MakePlan();
        ChangeUnit(UnitSystem.None, scale);
        ChangeUnit(UnitSystem.Millimeters, scale);
        Assert.That((Exists(wall), Host(door)), Is.EqualTo((true, (Guid?)wall)));
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,100"));
    }

    [Test]
    public void TwoChangesAtOnceAreBothFollowed()
    {
        (Guid wall, _) = MakePlan();
        OnRhino.Do(() =>
        {
            Doc.AdjustModelUnitSystem(UnitSystem.Centimeters, true);
            Doc.AdjustModelUnitSystem(UnitSystem.Meters, false);
        });
        OnRhino.WaitUntilIdle();
        AssertRight();
        Assert.That(Metres(wall), Is.EqualTo(900).Within(1e-6));
        Assert.That(Box(wall).Max.X, Is.EqualTo(915).Within(1e-3));
    }

    [Test]
    public void ADoorThatIsStillAllowedGivesNoMessage()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(2, 0);
        Assert.That(ChangeUnit(UnitSystem.Yards, false), Does.Not.Contain(TooLarge));
        Assert.That(Metres(wall), Is.EqualTo(4 * 0.9144).Within(1e-9));
    }

    [Test]
    public void AFileWhoseUnitChangedCanBeSavedOpenedAndImported()
    {
        (Guid wall, Guid door) = MakePlan();
        ChangeUnit(UnitSystem.Meters, false);
        string before = State();
        string file = File("unit.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        Assert.That(State(), Is.EqualTo(before));
        Select(door);
        OneAction(() => Type("_Move 0,0 1000,0"));
        NewModel(UnitSystem.Millimeters);
        Type($"_-Import {file} _Enter");
        AssertRight();
        Assert.That(Metres(wall), Is.EqualTo(9000).Within(1e-6));
        Assert.That(Box(wall).Max.X, Is.EqualTo(9150000).Within(1));
        Assert.That(Host(door), Is.EqualTo(wall));
    }

    [Test]
    public void AUnitThatChangedWithoutCurvaLiteIsFollowedToo()
    {
        (Guid wall, Guid door) = MakePlan();
        string before = State();
        string file = File("unit2.3dm");
        Type($"_-Save {file} _Enter");
        string changed = File("unit3.3dm");
        using (File3dm plain = File3dm.Read(file))
        {
            // This keeps the numbers.
            plain.Settings.ModelUnitSystem = UnitSystem.Meters;
            Assert.That(plain.Write(changed, 8), Is.True);
        }
        NewModel(UnitSystem.Meters);
        Open(changed);
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(Metres(wall), Is.EqualTo(9000).Within(1e-6));
        Select(door);
        OneAction(() => Type("_Move 0,0 1000,0"));
    }

    private static void Open(string file)
    {
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
    }
}