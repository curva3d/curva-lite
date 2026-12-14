using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>The panel with the levels, and what it does with the list, the views and the file.</summary>
public sealed class LevelTests : RhinoTest
{
    private static void InPanel(Action<LevelsPanel> use) => OnRhino.Do(() =>
    {
        using LevelsPanel panel = new();
        panel.Follow(null, EventArgs.Empty);
        use(panel);
    });

    /// <summary>The list as the panel shows it, one row in a line.</summary>
    private static string Shown()
    {
        string shown = "";
        InPanel(p => shown = string.Join("\n", p.Rows.Select(r =>
            string.Join("|", r.Name.Trim(), r.Current, r.Elevation, r.Height, r.CutPlaneHeight))));
        return shown;
    }

    /// <summary>Type in the row with this name.</summary>
    private static string Type(string row, Action<LevelRow> type)
    {
        string said = "";
        InPanel(p =>
        {
            type(p.Rows.First(r => r.Name.Trim() == row));
            said = p.Message;
        });
        return said;
    }

    private static void On(string row, Action<LevelsPanel, LevelRow> use) => InPanel(p =>
    {
        LevelRow found = p.Rows.First(r => r.Name.Trim() == row);
        p.Select(found.Id);
        use(p, found);
    });

    private static RhinoView View(string name) => Doc.Views.First(v => v.ActiveViewport.Name == name);

    private static void Activate(string view) => OnRhino.Do(() => Doc.Views.ActiveView = View(view));

    private static double PlaneOf(string view) => OnRhino.Get(() => View(view).ActiveViewport.ConstructionPlane().OriginZ);

    private static double? CutOf(string view) => OnRhino.Get(() => LevelViews.Cut(Doc, View(view).ActiveViewport)?.CutZ);

    private static string File(string name) => Path.Combine(Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    private static void Open(string file) => OnRhino.Do(() =>
    {
        Doc.Modified = false;
        Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
    });

    [Test]
    public void ANewFileHasOneLevelAndLookingChangesNothing()
    {
        OnRhino.Do(() => Doc.Modified = false);
        Assert.That(Shown(), Is.EqualTo("Building||0 m||\nFloor 1|✓|0 m||1.4 m"));
        Type("_-Levels");
        Assert.That(History, Does.Contain("Building: 0 m").And.Contain("Floor 1: 0 m"));
        Assert.That(OnRhino.Get(() => (Doc.Modified, Doc.Strings.Count)), Is.EqualTo((false, 0)));
    }

    [Test]
    public void EveryChangeIsOneStep()
    {
        OneAction(() => On("Floor 1", (p, _) => p.AddLevel()));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.True);
        OneAction(() => On("Floor 2", (p, _) => p.AddLevel()));
        Assert.That(Shown(), Is.EqualTo("Building||0 m||\nFloor 1|✓|0 m|3 m|1.4 m\nFloor 2||3 m|3 m|1.4 m\nFloor 3||6 m||1.4 m"));
        OneAction(() => Type("Floor 1", r => r.Height = "3.25"));
        OneAction(() => Type("Floor 2", r => r.Name = " First floor "));
        OneAction(() => Type("First floor", r => r.CutPlaneHeight = "1200 mm"));
        OneAction(() => Type("Floor 3", r => r.Elevation = "7"));
        Assert.That(Shown(), Is.EqualTo("Building||0 m||\nFloor 1|✓|0 m|3.25 m|1.4 m\nFirst floor||3.25 m|3.75 m|1.2 m\nFloor 3||7 m||1.4 m"));
        OneAction(() => Type("Building", r => r.Elevation = "10"));
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).Places.Select(p => p.Z).ToArray()), Is.EqualTo(new[] { 10, 13.25, 17 }));
        OneAction(() => On("First floor", (p, _) => p.Delete()));
        OneAction(() => InPanel(p => p.AddBuilding()));
        OneAction(() => Type("Building 2", r => r.Name = "Annex"));
        Assert.That(Shown(), Does.StartWith("Annex||0 m"));
        OneAction(() => On("Building", (p, _) => p.Delete()));
        Assert.That(Shown(), Is.EqualTo("Annex||0 m||\nFloor 1|✓|0 m||1.4 m"));
    }

    [Test]
    public void WhatIsRefusedChangesNothingAndSaysWhy()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        string before = State();
        Assert.That(Type("Floor 2", r => r.Elevation = "0"), Does.Contain("same elevation"));
        Assert.That(Type("Floor 2", r => r.Height = "3"), Does.Contain("top level"));
        Assert.That(Type("Floor 2", r => r.Elevation = "high"), Does.Contain("not a length"));
        Assert.That(Type("Floor 2", r => r.CutPlaneHeight = "0"), Does.Contain("more than zero"));
        Assert.That(Type("Floor 2", r => r.Name = " "), Does.Contain("needs a name"));
        Assert.That(Type("Building", r => r.Height = "3"), Is.Empty, "a building has no height");
        On("Building", (p, _) =>
        {
            p.Delete();
            Assert.That(p.Message, Does.Contain("last building"));
            p.ToggleCut();
            Assert.That(p.Message, Does.Contain("Select a level"));
        });
        Assert.That(State(), Is.EqualTo(before));
        On("Floor 2", (p, _) => p.Delete());
        On("Floor 1", (p, _) =>
        {
            p.Delete();
            Assert.That(p.Message, Does.Contain("last level"));
        });
    }

    [Test]
    public void TheListIsInTheUnitOfTheFile()
    {
        NewModel(UnitSystem.Millimeters);
        On("Floor 1", (p, _) => p.AddLevel());
        Type("Floor 1", r => r.Height = "2800");
        Assert.That(Shown(), Is.EqualTo("Building||0 mm||\nFloor 1|✓|0 mm|2800 mm|1400 mm\nFloor 2||2800 mm||1400 mm"));
        Activate("Top");
        On("Floor 2", (p, row) => p.MakeCurrent(row));
        Assert.That(PlaneOf("Top"), Is.EqualTo(2800).Within(1e-6));
    }

    [Test]
    public void NewWallsStandOnTheCurrentLevelOfTheView()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Activate("Top");
        On("Floor 2", (p, row) => p.MakeCurrent(row));
        Assert.That(Shown(), Does.Contain("Floor 2|✓").And.Contain("Floor 1||"));
        Assert.That((PlaneOf("Top"), PlaneOf("Perspective")), Is.EqualTo((3.0, 0.0)));
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Assert.That(Box(wall).Min.Z, Is.EqualTo(3).Within(1e-5));
        Assert.That(Record(door).Point()[2], Is.EqualTo(3).Within(1e-9));
        // The plane stays on its level, also by undo. Walls stay where they are.
        Type("Floor 1", r => r.Height = "3.5");
        Assert.That(PlaneOf("Top"), Is.EqualTo(3.5).Within(1e-9));
        Assert.That(Box(wall).Min.Z, Is.EqualTo(3).Within(1e-5));
        Type("_Undo");
        Assert.That(PlaneOf("Top"), Is.EqualTo(3).Within(1e-9));
        Activate("Perspective");
        Assert.That(Shown(), Does.Contain("Floor 1|✓"));
    }

    [Test]
    public void ACutIsOnlyInOneViewAndIsNoObject()
    {
        Guid low = OnRhino.Get(() => Doc.Objects.AddBox(new Box(new BoundingBox(0, 0, 0, 1, 1, 1))));
        Guid high = OnRhino.Get(() => Doc.Objects.AddBox(new Box(new BoundingBox(2, 0, 2, 3, 1, 3))));
        string before = State();
        Activate("Top");
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That((CutOf("Top"), CutOf("Perspective")), Is.EqualTo(((double?)1.4, (double?)null)));
        Assert.That(State(), Is.EqualTo(before), "nothing in the document");
        Point3d inLow = new(0, 0.5, 0), inHigh = new(2, 0.5, 2.5);
        Assert.That((IsDrawn("Top", inLow), IsDrawn("Top", inHigh)), Is.EqualTo((true, false)));
        Assert.That(IsDrawn("Perspective", new Point3d(2, 0, 2.5)), Is.True);
        string file = File("cut.3dm");
        Type($"_-Save {file} _Enter");
        using (File3dm plain = File3dm.Read(file))
        {
            Assert.That(plain.Objects.Select(o => o.Id), Is.EquivalentTo(new[] { low, high }));
        }
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(CutOf("Top"), Is.Null);
        Assert.That(IsDrawn("Top", inHigh), Is.True);
    }

    /// <summary>A file in millimetres with a list, a wall on Floor 2, and the top view on Floor 2 with the cut of Floor 1.</summary>
    private Guid MakeInMillimetres()
    {
        NewModel(UnitSystem.Millimeters);
        On("Floor 1", (p, _) => p.AddLevel());
        Type("Floor 1", r => r.Height = "2800");
        Activate("Top");
        On("Floor 2", (p, row) => p.MakeCurrent(row));
        Guid wall = Wall(0, 0, 4000, 0);
        On("Floor 1", (p, _) => p.ToggleCut());
        return wall;
    }

    private static void ChangeUnit(UnitSystem unit, bool scale)
    {
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(unit, scale));
        OnRhino.WaitUntilIdle();
        AssertRight();
    }

    private const string InMillimetres = "Building||0 mm||\nFloor 1||0 mm|2800 mm|1400 mm\nFloor 2|✓|2800 mm||1400 mm";
    private const string InScaledMetres = "Building||0 m||\nFloor 1||0 m|2.8 m|1.4 m\nFloor 2|✓|2.8 m||1.4 m";
    private const string InKeptMetres = "Building||0 m||\nFloor 1||0 m|2800 m|1400 m\nFloor 2|✓|2800 m||1400 m";

    [Test]
    public void ANewUnitWithTheModelScaledKeepsTheRealSizes()
    {
        Guid wall = MakeInMillimetres();
        Assert.That(Shown(), Is.EqualTo(InMillimetres));
        ChangeUnit(UnitSystem.Meters, true);
        Assert.That(Shown(), Is.EqualTo(InScaledMetres));
        Assert.That((PlaneOf("Top"), Box(wall).Min.Z), Is.EqualTo((2.8, 2.8)).Within(1e-6));
        Assert.That(CutOf("Top"), Is.EqualTo(1.4));
        // Rhino forgets every earlier step.
        Type("_Undo");
        AssertRight();
        Assert.That(Shown(), Is.EqualTo(InScaledMetres));
        OneAction(() => Type("Floor 1", r => r.Height = "3"));
        Assert.That(PlaneOf("Top"), Is.EqualTo(3).Within(1e-9));
    }

    [Test]
    public void ANewUnitWithoutScalingKeepsTheNumbers()
    {
        Guid wall = MakeInMillimetres();
        string text = State();
        ChangeUnit(UnitSystem.Meters, false);
        Assert.That(Shown(), Is.EqualTo(InKeptMetres));
        Assert.That(State(), Is.EqualTo(text), "nothing is written");
        Assert.That((PlaneOf("Top"), Box(wall).Min.Z), Is.EqualTo((2800.0, 2800.0)).Within(1e-3));
        Assert.That(CutOf("Top"), Is.EqualTo(1400));
        OneAction(() => Type("Floor 1", r => r.Height = "3000"));
        Assert.That(PlaneOf("Top"), Is.EqualTo(3000).Within(1e-6));
        // Back to the first unit, and back in time past the change: the steps before it have their own numbers.
        ChangeUnit(UnitSystem.Millimeters, false);
        Assert.That(Shown(), Does.Contain("Floor 1||0 mm|3000 mm|1400 mm"));
        Type("_Undo");
        Assert.That(Shown(), Is.EqualTo(InMillimetres));
        ChangeUnit(UnitSystem.Meters, false);
        Assert.That(Shown(), Is.EqualTo(InKeptMetres));
    }

    [TestCase(true, TestName = "TheStepsBeforeAScaledChangeDoNoHarm")]
    [TestCase(false, TestName = "UndoGoesPastAnUnscaledChange")]
    public void UndoAcrossUnits(bool scale)
    {
        // No wall: Curva Lite has no model of this document.
        NewModel(UnitSystem.Millimeters);
        OnRhino.Do(() => Doc.Objects.AddPoint(0, 0, 0));
        On("Floor 1", (p, _) => p.AddLevel());
        Type("Floor 1", r => r.Height = "2800");
        ChangeUnit(UnitSystem.Meters, scale);
        string now = Shown();
        Assert.That(now, Does.Contain(scale ? "|2.8 m|1.4 m" : "|2800 m|1400 m"));
        Type("_Undo");
        OnRhino.WaitUntilIdle();
        Assert.That(Shown(), scale ? Is.EqualTo(now) : Does.Contain("Floor 1|✓|0 m|3000 m|1400 m"));
        Type("_Undo");
        OnRhino.WaitUntilIdle();
        Assert.That(Shown(), scale ? Is.EqualTo(now) : Is.EqualTo("Building||0 m||\nFloor 1|✓|0 m||1400 m"));
        Type("_Redo");
        Type("_Redo");
        OnRhino.WaitUntilIdle();
        Assert.That(Shown(), Is.EqualTo(now));
    }

    [Test]
    public void AListThatWasNeverSavedFollowsTheUnitToo()
    {
        NewModel(UnitSystem.Millimeters);
        OnRhino.Do(() => Doc.Objects.AddBox(new Box(new BoundingBox(0, 0, 0, 1000, 1000, 2700))));
        Activate("Top");
        On("Floor 1", (p, _) => p.ToggleCut());
        ChangeUnit(UnitSystem.Meters, false);
        Assert.That((Shown(), CutOf("Top")), Is.EqualTo(("Building||0 m||\nFloor 1|✓|0 m||1400 m", (double?)1400)));
        string file = File("unit-levels.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        Assert.That(CutOf("Top"), Is.EqualTo(1400));
        // With a wall that was made before the change, nothing is written: its record tells the unit.
        NewModel(UnitSystem.Millimeters);
        Guid wall = Wall(0, 0, 4000, 0);
        ChangeUnit(UnitSystem.Meters, false);
        foreach (bool isMoved in new[] { false, true })
        {
            if (isMoved)
            {
                Select(wall);
                Type("_Move 0,0 0,1000");
            }
            Type($"_-Save {File($"unit-walls{isMoved}.3dm")} _Enter");
            Assert.That(OnRhino.Get(() => Doc.Strings.GetValue("CurvaLite", "Levels") is { Length: > 0 }), Is.EqualTo(isMoved));
            NewModel(UnitSystem.Meters);
            Open(File($"unit-walls{isMoved}.3dm"));
            Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).Places[0].CutZ), Is.EqualTo(1400));
            Assert.That(OnRhino.Get(() => Doc.Modified), Is.False);
        }
        // An empty file has no numbers to keep.
        NewModel(UnitSystem.Millimeters);
        ChangeUnit(UnitSystem.Meters, false);
        Assert.That(Shown(), Is.EqualTo("Building||0 m||\nFloor 1|✓|0 m||1.4 m"));
        Assert.That(OnRhino.Get(() => Doc.Strings.GetValue("CurvaLite", "Levels")), Is.Null.Or.Empty);
    }

    /// <summary>Without walls, Rhino can undo its command for the unit. It gives back the unit too.</summary>
    [TestCase("_Yes", true)]
    [TestCase("_Yes", false)]
    [TestCase("_No", true)]
    [TestCase("_No", false)]
    public void RhinosCommandCanBeUndone(string scale, bool hasList)
    {
        NewModel(UnitSystem.Millimeters);
        Type("_Point 1000,0,0");
        Activate("Top");
        if (hasList)
        {
            On("Floor 1", (p, _) => p.AddLevel());
            On("Floor 2", (p, row) => p.MakeCurrent(row));
        }
        On("Floor 1", (p, _) => p.ToggleCut());
        (string, double, double?) Now() => (Shown(), PlaneOf("Top"), CutOf("Top"));
        (string, double, double?) before = Now();
        Type($"_-DocumentProperties _Units _ModelUnits _UnitSystem _Meters _Enter _Enter {scale} _Enter");
        OnRhino.WaitUntilIdle();
        (string, double, double?) after = Now();
        Assert.That(after.Item3, Is.EqualTo(scale == "_Yes" ? 1.4 : 1400));
        Assert.That(after.Item2, Is.EqualTo(!hasList ? 0 : scale == "_Yes" ? 3 : 3000));
        Type("_Undo");
        OnRhino.WaitUntilIdle();
        bool isBack = OnRhino.Get(() => Doc.ModelUnitSystem) == UnitSystem.Millimeters;
        TestContext.Out.WriteLine($"{scale} {hasList}: the unit is {(isBack ? "back" : "not back")}");
        if (isBack)
        {
            Assert.That(Now(), Is.EqualTo(before));
            Type("_Redo");
            OnRhino.WaitUntilIdle();
            Assert.That(Now(), Is.EqualTo(after));
        }
        else
        {
            Assert.That(CutOf("Top"), Is.EqualTo(after.Item3));
        }
    }

    /// <summary>As the first version of levels wrote it.</summary>
    [TestCase(true, 2.8, TestName = "AListWithoutAUnitIsScaled")]
    [TestCase(false, 2800, TestName = "AListWithoutAUnitKeepsItsNumbers")]
    public void AListWithoutAUnit(bool scale, double height)
    {
        NewModel(UnitSystem.Millimeters);
        OnRhino.Do(() => Doc.Strings.SetString("CurvaLite", "Levels", """
            {"version":1,"buildings":[{"id":"00000000-0000-0000-0000-000000000001","name":"Building","elevation":0,"levels":[
            {"id":"00000000-0000-0000-0000-000000000002","name":"Floor 1","elevation":0,"cut_plane_height":1.4},
            {"id":"00000000-0000-0000-0000-000000000003","name":"Floor 2","elevation":2.8,"cut_plane_height":1.4}]}]}
            """));
        OnRhino.WaitUntilIdle();
        ChangeUnit(UnitSystem.Meters, scale);
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).Places[1].Z), Is.EqualTo(height));
        ChangeUnit(UnitSystem.Millimeters, scale);
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).Places[1].Z), Is.EqualTo(2.8));
    }

    [Test]
    public void AUnitThatBreaksALimitLosesNoLevel()
    {
        Wall(0, 0, 4, 0);
        On("Floor 1", (p, _) => p.AddLevel());
        Activate("Top");
        On("Floor 2", (p, _) => p.ToggleCut());
        foreach ((UnitSystem unit, double by) in new[] { (UnitSystem.Microns, 1e-6), (UnitSystem.Kilometers, 1e3), (UnitSystem.AstronomicalUnits, 149597870700.0) })
        {
            OnRhino.Do(RhinoApp.ClearCommandHistoryWindow);
            ChangeUnit(unit, false);
            bool isPast = by is < 1e-3 or > 1e5;
            Assert.That(OnRhino.Get(() => RhinoApp.CommandHistoryWindowText).Contains("They all stay"), Is.EqualTo(isPast), $"{unit}");
            InPanel(p => Assert.That((p.Rows.Count, p.Message.Contains("They all stay")), Is.EqualTo((3, isPast))));
            Assert.That(CutOf("Top"), Is.EqualTo(4.4 * by).Within(by * 1e-6));
            OneAction(() => Type("Floor 1", r => r.Height = "3.5"));
            Type("_Undo");
            Assert.That(Shown().Split("\n")[1], Does.Match(@"Floor 1\|✓\|0 .+\|3 .+\|1.4 "));
        }
        ChangeUnit(UnitSystem.Meters, false);
        Assert.That(Shown(), Is.EqualTo("Building||0 m||\nFloor 1|✓|0 m|3 m|1.4 m\nFloor 2||3 m||1.4 m"));
    }

    [TestCase("_Yes", InScaledMetres, TestName = "RhinosCommandScalesTheLevels")]
    [TestCase("_No", InKeptMetres, TestName = "RhinosCommandKeepsTheNumbersOfLevels")]
    public void RhinosCommand(string scale, string shown)
    {
        MakeInMillimetres();
        Type($"_-DocumentProperties _Units _ModelUnits _UnitSystem _Meters _Enter _Enter {scale} _Enter");
        OnRhino.WaitUntilIdle();
        AssertRight();
        Assert.That(Shown(), Is.EqualTo(shown));
    }

    [TestCase(true, 1.4, TestName = "AUnitScaledWithoutCurvaLiteIsFollowedByLevels")]
    [TestCase(false, 1400, TestName = "AUnitChangedWithoutCurvaLiteIsFollowedByLevels")]
    public void WithoutCurvaLite(bool scale, double cut)
    {
        Guid wall = MakeInMillimetres();
        string file = File($"elsewhere{scale}.3dm"), changed = File($"elsewhere{scale}2.3dm");
        Type($"_-Save {file} _Enter");
        using (File3dm plain = File3dm.Read(file))
        {
            plain.Settings.ModelUnitSystem = UnitSystem.Meters;
            if (scale)
            {
                // What Rhino does to a block when it scales the model.
                File3dmObject block = plain.Objects.FindId(wall);
                GeometryBase scaled = block.Geometry.Duplicate();
                scaled.Transform(Transform.Scale(Point3d.Origin, 0.001));
                ObjectAttributes attributes = block.Attributes.Duplicate();
                plain.Objects.Delete(wall);
                Assert.That(plain.Objects.Add(scaled, attributes), Is.EqualTo(wall));
            }
            Assert.That(plain.Write(changed, 8), Is.True);
        }
        NewModel(UnitSystem.Meters);
        Open(changed);
        Assert.That(CutOf("Top"), Is.EqualTo(cut));
        // A wall that was scaled elsewhere is made again, which changes the file. Levels alone never do.
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.EqualTo(scale));
    }

    /// <summary>Whether something dark is drawn at a point: the edge of a box.</summary>
    private static bool IsDrawn(string view, Point3d at) => OnRhino.Get(() =>
    {
        RhinoView seen = View(view);
        seen.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, 0, 4, 2, 3));
        System.Drawing.Size size = seen.ActiveViewport.Size;
        Point2d place = seen.ActiveViewport.WorldToClient(at);
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(size, DisplayModeDescription.FindByName("Wireframe"));
        IEnumerable<int> near = Enumerable.Range(-3, 7);
        return near.SelectMany(x => near.Select(y => (X: (int)place.X + x, Y: (int)place.Y + y)))
            .Any(p => picture.GetPixel(p.X, p.Y).GetBrightness() < 0.2);
    });

    [Test]
    public void ACutFollowsItsLevel()
    {
        Activate("Top");
        On("Floor 1", (p, _) => p.ToggleCut());
        OneAction(() => Type("Floor 1", r => r.CutPlaneHeight = "1"));
        Assert.That(CutOf("Top"), Is.EqualTo(1));
        Type("Building", r => r.Elevation = "5");
        Assert.That(CutOf("Top"), Is.EqualTo(6));
        InPanel(p => p.AddBuilding());
        On("Building", (p, _) => p.Delete());
        Assert.That(CutOf("Top"), Is.Null, "its level is gone");
        Type("_Undo");
        Assert.That(CutOf("Top"), Is.EqualTo(6));
    }

    [Test]
    public void AFloorPlanIsATopViewWithTheCut()
    {
        Wall(0, 0, 4, 0);
        Door(2, 0);
        On("Floor 1", (p, _) => p.AddLevel());
        Activate("Front");
        On("Floor 1", (p, _) => p.ShowPlan());
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            Assert.That(LevelViews.IsPlan(view), Is.True);
            Assert.That(LevelViews.Cut(Doc, view)?.CutZ, Is.EqualTo(1.4));
            Assert.That(view.ConstructionPlane().ZAxis.IsParallelTo(Vector3d.ZAxis), Is.EqualTo(1));
            view.GetFrustumNearPlane(out _);
            Assert.That(view.IsVisible(new BoundingBox(0, -0.1, 0, 4, 0.1, 1)), Is.True);
        });
    }

    [Test]
    public void AFileKeepsItsLevelsAndTheCutsOfItsViews()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Type("Floor 2", r => r.Name = "Attic");
        Activate("Top");
        On("Attic", (p, row) =>
        {
            p.MakeCurrent(row);
            p.ToggleCut();
        });
        string shown = Shown(), state = State(), file = File("levels.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Assert.That(Shown(), Does.Not.Contain("Attic"));
        Open(file);
        Assert.That(State(), Is.EqualTo(state));
        Assert.That((CutOf("Top"), CutOf("Perspective")), Is.EqualTo(((double?)4.4, (double?)null)));
        Activate("Top");
        Assert.That(Shown(), Is.EqualTo(shown));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
    }

    [Test]
    public void AnImportKeepsTheLevelsOfThisFile()
    {
        Wall(0, 0, 4, 0);
        On("Floor 1", (p, _) => p.AddLevel());
        string file = File("their-levels.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        string shown = Shown();
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Shown(), Is.EqualTo(shown), "a file without a list");
        Type("Floor 1", r => r.Name = "Ours");
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Shown(), Does.Contain("Ours").And.Not.Contain("Floor 2"));
    }

    [Test]
    public void ListsThatCannotBeReadDoNoHarm()
    {
        void Put(string text) => OnRhino.Do(() => Doc.Strings.SetString("CurvaLite", "Levels", text));
        foreach (string damaged in new[] { "nonsense", "[]", """{"version":1,"buildings":null}""", """{"version":1,"buildings":[{}]}""" })
        {
            Put(damaged);
            Assert.That(Shown(), Is.EqualTo("Building||0 m||\nFloor 1|✓|0 m||1.4 m"));
        }
        const string newer = """{"version":2,"towers":[]}""";
        Put(newer);
        Activate("Top");
        InPanel(p =>
        {
            Assert.That(p.Rows, Is.Empty);
            Assert.That(p.Message, Does.Contain("newer version"));
            p.AddBuilding();
            p.AddLevel();
            p.ToggleCut();
        });
        Type("_-Levels");
        Assert.That(History, Does.Contain("newer version"));
        Assert.That(OnRhino.Get(() => Doc.Strings.GetValue("CurvaLite", "Levels")), Is.EqualTo(newer));
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr window, IntPtr target, uint how);

    /// <summary>The panel, and floor plans with layered walls and doors, with and without the cut.</summary>
    [Test]
    public void LevelsLookRight()
    {
        string? folder = Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        Type("_-Wall _Style Outside_wall_350_mm 0,0 6,0 6,4 0,4 0,0 _Enter _Enter");
        Type("_-Wall _Style Partition_100_mm 3.5,0 3.5,4 _Enter _Enter");
        Type("_-Door 1.5,0 1.5,1 _Enter");
        Type("_-Door 3.5,2 4.5,2 _Enter");
        Type("_-Opening _Elevation 0.8 _Height 1.2 _Width 1.5 4.8,0 _Enter");
        On("Floor 1", (p, _) => p.AddLevel());
        On("Floor 2", (p, _) => p.AddLevel());
        Type("Floor 1", r => r.Height = "3.2");
        Activate("Top");
        On("Floor 2", (p, row) => p.MakeCurrent(row));
        Type("_-Wall _Style Outside_wall_350_mm 0,0 6,0 _Enter _Enter");
        On("Floor 1", (p, row) => p.MakeCurrent(row));
        void Save(string name, string view, string mode) => OnRhino.Do(() =>
        {
            using System.Drawing.Bitmap picture = View(view).CaptureToBitmap(
                new System.Drawing.Size(1200, 800), DisplayModeDescription.FindByName(mode));
            picture.Save(Path.Combine(folder!, name + ".png"));
        });
        OnRhino.Do(() => View("Top").ActiveViewport.ZoomExtents());
        Save("plan-without-cut", "Top", "Wireframe");
        On("Floor 1", (p, _) => p.ShowPlan());
        foreach (string mode in new[] { "Wireframe", "Shaded", "Rendered", "Technical", "Arctic" })
        {
            Save($"plan-{mode.ToLowerInvariant()}", "Top", mode);
        }
        Select(Ids(ObjectKind.Wall)[0], Ids(ObjectKind.Door)[0]);
        Save("plan-selected", "Top", "Wireframe");
        Select();
        OnRhino.Do(() => View("Top").ActiveViewport.ZoomBoundingBox(new BoundingBox(0.6, -0.5, 0, 2.4, 0.9, 1)));
        Save("plan-door", "Top", "Wireframe");
        Activate("Perspective");
        On("Floor 1", (p, _) => p.ToggleCut());
        OnRhino.Do(() => View("Perspective").ActiveViewport.ZoomExtents());
        Save("perspective-cut", "Perspective", "Shaded");
        OnRhino.Do(() => Assert.That(RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_Levels", false), Is.True));
        Thread.Sleep(1500);
        OnRhino.Do(() =>
        {
            Assert.That(Rhino.UI.Panels.IsPanelVisible(typeof(LevelsPanel).GUID), Is.True);
            Assert.That(Rhino.UI.Panels.GetPanel<LevelsPanel>(Doc).Rows, Has.Count.EqualTo(4));
            Rhino.UI.Panels.ClosePanel(typeof(LevelsPanel).GUID);
        });
        Eto.Forms.Form window = null!;
        OnRhino.Do(() =>
        {
            // In a window of its own, as it is when it is not docked.
            window = new Eto.Forms.Form { Title = "Levels", Content = new LevelsPanel(), ClientSize = new Eto.Drawing.Size(480, 300), ShowActivated = false };
            window.Show();
        });
        Thread.Sleep(1000);
        OnRhino.Do(() =>
        {
            float scale = window.LogicalPixelSize;
            using System.Drawing.Bitmap picture = new((int)(window.Width * scale), (int)(window.Height * scale));
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(picture))
            {
                IntPtr target = g.GetHdc();
                PrintWindow(window.NativeHandle, target, 2);
                g.ReleaseHdc(target);
            }
            picture.Save(Path.Combine(folder!, "panel.png"));
            window.Close();
        });
    }

    /// <summary>The lines in a plan are only for what can be seen, and change with the walls.</summary>
    [Test]
    public void APlanShowsTheLayersAndTheSwing()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Guid door = Door(2, 0);
        CutLines[] lines = OnRhino.Get(() => Models.For(Doc).Core.CutLines(1.4));
        Assert.That(lines.Select(l => l.Id), Is.EquivalentTo(new[] { wall, door }));
        Assert.That(lines.Single(l => l.Id == wall).Lines, Has.Length.EqualTo(6), "three lines, on both sides of the door");
        OnRhino.Do(() =>
        {
            foreach (RhinoObject item in new[] { wall, door }.Select(Doc.Objects.FindId))
            {
                item.Attributes.ObjectColor = System.Drawing.Color.Black;
                item.Attributes.ColorSource = ObjectColorSource.ColorFromObject;
                item.CommitChanges();
            }
        });
        double[][] arc = lines.Single(l => l.Id == door).Lines.First(l => l.Length > 4);
        Point3d swing = OnRhino.Get(() => Doc.Objects.FindId(door) is InstanceObject block ? block.InstanceXform
            * new Point3d(arc[arc.Length / 2][0], arc[arc.Length / 2][1], 0) : Point3d.Origin);
        Point3d layer = new(0.8, 0.035, 1.4);
        (bool, bool) Seen() => (IsDrawn("Top", swing), IsDrawn("Top", layer));
        Assert.That(Seen().Item1, Is.False, "without a cut the door shows only its solids");
        Activate("Top");
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(Seen(), Is.EqualTo((true, true)));
        OnRhino.Do(() => Doc.Objects.Hide(door, true));
        Assert.That(Seen(), Is.EqualTo((false, true)), "a hidden door");
        OnRhino.Do(() =>
        {
            Doc.Objects.Show(door, true);
            using Display.PreviewConduit preview = new(Doc);
            preview.Show(Edits.Transform([door], new JsonObject { ["kind"] = "move", ["by"] = Edits.Numbers(-1.2, 0, 0) }));
            Assert.That(IsDrawn("Top", swing), Is.False, "a preview draws the door elsewhere");
        });
        Assert.That(Seen(), Is.EqualTo((true, true)));
    }
}