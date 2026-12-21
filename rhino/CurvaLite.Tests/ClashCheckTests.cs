using CurvaLite.Clashes;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The clash tests: what the check finds, how a test is kept, and what the exports write.</summary>
public sealed class ClashCheckTests : RhinoTest
{
    private const double Tolerance = 0.001;

    [Test]
    public void AnOverlapIsAHardClashWithItsVolume()
    {
        List<Clash> found = Check(Box(0, 0, 0, 1, 1, 1), Box(0.5, 0, 0, 1.5, 1, 1), new ClashTest { Hard = true, Tolerance = 0 });
        Assert.That(found, Has.Count.EqualTo(1));
        Assert.That(found[0].Hard, Is.True);
        Assert.That(found[0].Value, Is.EqualTo(0.5).Within(1e-3));
        Assert.That(found[0].Kind, Is.EqualTo("Hard clash"));
    }

    [Test]
    public void AGapIsASoftClashWithItsDistance()
    {
        List<Clash> found = Check(Box(0, 0, 0, 1, 1, 1), Box(1.3, 0, 0, 2.3, 1, 1), new ClashTest { Hard = false, Soft = true, Clearance = 0.5 });
        Assert.That(found, Has.Count.EqualTo(1));
        Assert.That(found[0].Hard, Is.False);
        Assert.That(found[0].Value, Is.EqualTo(0.3).Within(1e-3));
        Assert.That(found[0].Kind, Is.EqualTo("Soft clash"));
    }

    [Test]
    public void AGapBiggerThanTheClearanceIsNoClash()
    {
        Assert.That(Check(Box(0, 0, 0, 1, 1, 1), Box(1.3, 0, 0, 2.3, 1, 1), new ClashTest { Hard = false, Soft = true, Clearance = 0.2 }), Is.Empty);
    }

    [Test]
    public void TouchingFacesAreNotAHardClash()
    {
        Assert.That(Check(Box(0, 0, 0, 1, 1, 1), Box(1, 0, 0, 2, 1, 1), new ClashTest { Hard = true }), Is.Empty);
    }

    [Test]
    public void AnOverlapBelowTheToleranceIsNoClash()
    {
        Assert.That(Check(Box(0, 0, 0, 1, 1, 1), Box(0.5, 0, 0, 1.5, 1, 1), new ClashTest { Hard = true, Tolerance = 1 }), Is.Empty);
    }

    [Test]
    public void AnObjectIsNeverCheckedAgainstItself()
    {
        ClashObject item = Solid("Wall", Box(0, 0, 0, 1, 1, 1));
        Assert.That(OnRhino.Get(() => ClashFinder.Run(new ClashTest { Hard = true }, [item], [item], Tolerance, CancellationToken.None)), Is.Empty);
    }

    [Test]
    public void FiltersKeepOnlyTheKindsAndLayersTicked()
    {
        ClashObject wall = Solid("Wall", Box(0, 0, 0, 1, 1, 1)) with { Layer = "Walls" };
        ClashObject door = Solid("Door", Box(0, 0, 0, 1, 1, 1)) with { Layer = "Doors" };
        Assert.That(ClashObjects.Passes(wall, new ClashSet { Types = ["Wall"] }), Is.True);
        Assert.That(ClashObjects.Passes(door, new ClashSet { Types = ["Wall"] }), Is.False);
        Assert.That(ClashObjects.Passes(door, new ClashSet { Types = ["Wall", "Door"], Layers = ["Walls"] }), Is.False);
        Assert.That(ClashObjects.Passes(door, new ClashSet { Layers = ["Doors"], Levels = ["Level 2"] }), Is.False);
        Assert.That(ClashObjects.Passes(door, new ClashSet { AllObjects = false, Picked = [wall.Id] }), Is.False);
        Assert.That(ClashObjects.Passes(door, new ClashSet { AllObjects = false, Picked = [door.Id] }), Is.True);
    }

    [Test]
    public void ATestWithoutHardOrSoftClashRefuses()
    {
        Assert.That(new ClashTest { Hard = false, Soft = false }.Problem(), Is.EqualTo("Turn on hard clash or soft clash."));
        Assert.That(new ClashTest { A = new ClashSet { AllObjects = false } }.Problem(), Is.Not.Null);
        Assert.That(new ClashTest { Tolerance = -1 }.Problem(), Is.Not.Null);
    }

    [Test]
    public void AMovedObjectIsCheckedAtItsNewPlace()
    {
        Guid first = Box3(0, 0, 0, 1, 1, 1);
        Guid second = Box3(5, 0, 0, 6, 1, 1);
        ClashTest test = new() { Hard = true };
        Assert.That(CheckDocument(test), Is.Empty);
        OnRhino.Do(() => Doc.Objects.Transform(second, Transform.Translation(-4.5, 0, 0), true));
        Assert.That(CheckDocument(test), Has.Count.EqualTo(1));
        OnRhino.Do(() => Doc.Objects.Transform(second, Transform.Translation(3, 0, 0), true));
        Assert.That(CheckDocument(test), Is.Empty);
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(first) is not null), Is.True);
    }

    [Test]
    public void ANewTestIsPausedAndPausingKeepsItsSettings()
    {
        ClashTest test = new();
        OnRhino.Do(() => ClashTestStore.Put(Doc, test, "New clash test"));
        Assert.That(OnRhino.Get(() => ClashTestStore.Load(Doc).Single().Running), Is.False);
        OnRhino.Do(() => ClashService.SetRunning(Doc, test.Id, true));
        Assert.That(OnRhino.Get(() => ClashTestStore.Load(Doc).Single().Running), Is.True);
        OnRhino.Do(() => ClashService.SetRunning(Doc, test.Id, false));
        Assert.That(OnRhino.Get(() => ClashService.IsChecking(Doc, test.Id)), Is.False);
        Assert.That(OnRhino.Get(() => ClashTestStore.Load(Doc).Single().Name), Is.EqualTo(test.Name));
    }

    [Test]
    public void TestsAreSavedWithTheDocumentAndUndone()
    {
        ClashTest test = new() { Name = "Walls against doors", Hard = true, Clearance = 0.05 };
        OnRhino.Do(() => ClashTestStore.Put(Doc, test, "New clash test"));
        string saved = OnRhino.Get(() => new DocumentText(Doc, "ClashTests").Value ?? "");
        Assert.That(saved, Does.Contain("Walls against doors"));
        ClashTest read = OnRhino.Get(() => ClashTestStore.Load(Doc).Single());
        Assert.That(read.Clearance, Is.EqualTo(0.05));
        Assert.That(read.Id, Is.EqualTo(test.Id));
        OnRhino.Do(() => ClashTestStore.Delete(Doc, test.Id));
        Assert.That(OnRhino.Get(() => ClashTestStore.Load(Doc)), Is.Empty);
    }

    [Test]
    public void TheCsvWritesTheHeadingsAndOneLinePerClash()
    {
        Clash clash = Found(Box(0, 0, 0, 1, 1, 1), Box(0.5, 0, 0, 1.5, 1, 1));
        string path = Path.Combine(Path.GetTempPath(), $"clash-{Guid.NewGuid():N}.csv");
        try
        {
            ClashExport.Write(path, [clash]);
            string[] lines = File.ReadAllLines(path);
            Assert.That(lines[0], Is.EqualTo("Type,Volume / distance,Set A,Set B"));
            Assert.That(lines[1], Does.StartWith("Hard clash,0.5,"));
            ClashExport.Write(path, []);
            Assert.That(File.ReadAllLines(path), Has.Length.EqualTo(1));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void TheXmlWritesOneElementPerClash()
    {
        string xml = ClashExport.Xml([Found(Box(0, 0, 0, 1, 1, 1), Box(0.5, 0, 0, 1.5, 1, 1))]);
        Assert.That(xml, Does.Contain("<Clashes>"));
        Assert.That(xml, Does.Contain("<Type>Hard clash</Type>"));
        Assert.That(xml, Does.Contain("<Volume_or_distance>0.5</Volume_or_distance>"));
    }

    [Test]
    public void UndoAndRedoGoThroughNewChangedAndDeletedTests()
    {
        ClashTest test = new() { Name = "First" };
        OnRhino.Do(() => ClashTestStore.Put(Doc, test, "New clash test"));
        OnRhino.Do(() => ClashTestStore.Put(Doc, test with { Name = "Second" }, "Change clash test"));
        OnRhino.Do(() => ClashTestStore.Delete(Doc, test.Id));
        Assert.That(Names(), Is.Empty);
        Type("_Undo");
        Assert.That(Names(), Is.EqualTo(new[] { "Second" }));
        Type("_Undo");
        Assert.That(Names(), Is.EqualTo(new[] { "First" }));
        Type("_Undo");
        Assert.That(Names(), Is.Empty);
        Type("_Redo");
        Assert.That(Names(), Is.EqualTo(new[] { "First" }));
        Type("_Redo");
        Assert.That(Names(), Is.EqualTo(new[] { "Second" }));
        Type("_Redo");
        Assert.That(Names(), Is.Empty);
    }

    [Test]
    public void ACylinderBesideAWallIsAtItsRadiusGap()
    {
        Clash found = Soft(
            Box(0, 0, 0, 4, 0.2, 3),
            Round(new Point3d(2, 2, 0), 0.2, 3), 2);
        Assert.That(found.Value, Is.EqualTo(1.6).Within(1e-3));
    }

    [Test]
    public void TwoCrossingPipesAreAtTheGapOfTheirAxesLessTheRadii()
    {
        Brep first = Brep.CreateFromCylinder(new Cylinder(new Circle(new Plane(new Point3d(-2, 0, 0), new Vector3d(0, 1, 0), new Vector3d(0, 0, 1)), 0.1), 4), true, true);
        Brep second = Brep.CreateFromCylinder(new Cylinder(new Circle(new Plane(new Point3d(0, -2, 1), new Vector3d(0, 0, 1), new Vector3d(1, 0, 0)), 0.1), 4), true, true);
        Clash found = SoftBreps(first, second, 1.5);
        Assert.That(found.Value, Is.EqualTo(0.8).Within(1e-3));
    }

    [Test]
    public void ASlabAboveAColumnIsAtItsHeightGap()
    {
        Clash found = Soft(
            Box(-1, -1, 3.4, 2, 2, 3.8),
            Round(new Point3d(0.5, 0.5, 0), 0.2, 3), 1);
        Assert.That(found.Value, Is.EqualTo(0.4).Within(1e-3));
    }

    private static Clash Soft(BoundingBox a, Brep b, double clearance) =>
        SoftBreps(Brep.CreateFromBox(a), b, clearance);

    private static Clash SoftBreps(Brep a, Brep b, double clearance)
    {
        ClashObject first = new(Guid.NewGuid(), "Wall", "Wall", "", "", [a], a.GetBoundingBox(true));
        ClashObject second = new(Guid.NewGuid(), "Door", "Door", "", "", [b], b.GetBoundingBox(true));
        List<Clash> found = OnRhino.Get(() => ClashFinder.Run(new ClashTest { Hard = false, Soft = true, Clearance = clearance }, [first], [second], Tolerance, CancellationToken.None));
        Assert.That(found, Has.Count.EqualTo(1));
        return found[0];
    }

    private static Brep Round(Point3d at, double radius, double height) =>
        Brep.CreateFromCylinder(new Cylinder(new Circle(new Plane(at, Vector3d.ZAxis), radius), height), true, true);

    private List<string> Names() => OnRhino.Get(() => ClashTestStore.Load(Doc).Select(t => t.Name).ToList());

    [Test]
    public void OneSolidInsideAnotherIsAHardClashWithTheVolumeOfTheInnerOne()
    {
        List<Clash> found = Check(Box(0, 0, 0, 1, 1, 1), Box(0.25, 0.25, 0.25, 0.75, 0.75, 0.75), new ClashTest { Hard = true });
        Assert.That(found, Has.Count.EqualTo(1));
        Assert.That(found[0].Value, Is.EqualTo(0.125).Within(1e-3));
    }

    [Test]
    public void OneSolidInsideAnotherIsAtDistanceZeroForASoftClash()
    {
        List<Clash> found = Check(Box(0, 0, 0, 1, 1, 1), Box(0.4, 0.4, 0.4, 0.6, 0.6, 0.6), new ClashTest { Hard = false, Soft = true, Clearance = 0.1 });
        Assert.That(found, Has.Count.EqualTo(1));
        Assert.That(found[0].Value, Is.EqualTo(0).Within(1e-6));
        Assert.That(found[0].Hard, Is.False);
    }

    [Test]
    public void TwoSolidsThatShareFacePlanesAndOverlapAreAHardClash()
    {
        List<Clash> found = Check(Box(0, 0, 0, 2, 1, 1), Box(1, 0, 0, 3, 1, 1), new ClashTest { Hard = true });
        Assert.That(found, Has.Count.EqualTo(1));
        Assert.That(found[0].Kind, Is.EqualTo("Hard clash"));
        Assert.That(found[0].Value, Is.EqualTo(1).Within(1e-3));
    }

    [Test]
    public void TwoSolidsThatOnlyTouchAreNotAHardClash()
    {
        List<Clash> found = Check(Box(0, 0, 0, 1, 1, 1), Box(0, 0, 1, 1, 1, 2), new ClashTest { Hard = true });
        Assert.That(found, Is.Empty);
    }

    [Test]
    public void HiddenAndLockedObjectsAreCheckedToo()
    {
        Guid hidden = Box3(0, 0, 0, 1, 1, 1);
        Guid locked = Box3(0.5, 0, 0, 1.5, 1, 1);
        OnRhino.Do(() =>
        {
            Doc.Objects.Hide(hidden, true);
            Doc.Objects.Lock(locked, true);
        });
        List<ClashObject> all = OnRhino.Get(() => ClashObjects.Gather(Doc));
        Assert.That(all.Select(o => o.Id), Does.Contain(hidden).And.Contain(locked));
        Assert.That(CheckDocument(new ClashTest { Hard = true }), Has.Count.EqualTo(1));
    }

    [Test]
    public void APlainRhinoSolidBesideACurvaLiteWallIsChecked()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Box3(1, -0.1, 0, 2, 0.1, 1);
        List<ClashObject> all = OnRhino.Get(() => ClashObjects.Gather(Doc));
        Assert.That(all.Select(o => o.Type), Does.Contain("Solid").And.Contain("Wall"));
        Assert.That(all.Single(o => o.Id == wall).Type, Is.EqualTo("Wall"));
        Assert.That(CheckDocument(new ClashTest { Hard = true }), Has.Count.EqualTo(1));
    }

    [Test]
    public void TheTestsAreReadBackWhenTheFileIsOpened()
    {
        ClashTest test = new() { Name = "Saved", Hard = true, Tolerance = 0.01, Soft = true, Clearance = 0.05, A = new ClashSet { Types = ["Wall"] } };
        OnRhino.Do(() => ClashTestStore.Put(Doc, test, "New clash test"));
        string path = Path.Combine(Path.GetTempPath(), $"clash-{Guid.NewGuid():N}.3dm");
        try
        {
            OnRhino.Do(() => Doc.Write3dmFile(path, new Rhino.FileIO.FileWriteOptions()));
            RhinoDoc? opened = OnRhino.Get(() => RhinoDoc.OpenHeadless(path));
            Assert.That(opened, Is.Not.Null);
            try
            {
                ClashTest read = OnRhino.Get(() => ClashTestStore.Load(opened!).Single());
                Assert.That(read.Name, Is.EqualTo("Saved"));
                Assert.That(read.Tolerance, Is.EqualTo(0.01).Within(1e-9));
                Assert.That(read.Clearance, Is.EqualTo(0.05).Within(1e-9));
                Assert.That(read.A.Types, Is.EqualTo(new[] { "Wall" }));
                Assert.That(read.Soft && read.Hard, Is.True);
            }
            finally
            {
                OnRhino.Do(() => opened?.Dispose());
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void ATestThatThrowsIsShownAsFailedAndIsNotChecking()
    {
        ClashTest test = new() { Hard = true, Running = true };
        ClashObject first = new(Guid.NewGuid(), "Broken A", "Solid", "", "", [null!], Box(0, 0, 0, 1, 1, 1));
        ClashObject second = new(Guid.NewGuid(), "Broken B", "Solid", "", "", [null!], Box(0, 0, 0, 1, 1, 1));
        OnRhino.Do(() => ClashService.Launch(Doc, test, [first], [second]));
        WaitWhileChecking(test.Id);
        Assert.That(OnRhino.Get(() => ClashService.IsChecking(Doc, test.Id)), Is.False);
        Assert.That(OnRhino.Get(() => ClashService.Failure(Doc, test.Id)), Is.Not.Null);
    }

    [Test]
    public void AMovedObjectClearsTheShownClash()
    {
        Guid first = Box3(0, 0, 0, 1, 1, 1);
        Guid second = Box3(0.5, 0, 0, 1.5, 1, 1);
        ClashTest test = new() { Hard = true };
        List<Clash> found = CheckDocument(test);
        OnRhino.Do(() => ClashDisplay.Show(Doc, found.Single()));
        Assert.That(OnRhino.Get(() => ClashDisplay.Current.Clash), Is.Not.Null);
        OnRhino.Do(() => Doc.Objects.Transform(second, Transform.Translation(5, 0, 0), true));
        Assert.That(OnRhino.Get(() => ClashDisplay.Current.Clash), Is.Null);
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(first) is not null), Is.True);
    }

    [Test]
    public void ClosingTheDocumentClearsTheShownClash()
    {
        Guid first = Box3(0, 0, 0, 1, 1, 1);
        Guid second = Box3(0.5, 0, 0, 1.5, 1, 1);
        Assert.That(first, Is.Not.EqualTo(second));
        Clash found = CheckDocument(new ClashTest { Hard = true }).Single();
        OnRhino.Do(() => ClashDisplay.Show(Doc, found));
        OnRhino.Do(() => ClashService.Forget(Doc));
        Assert.That(OnRhino.Get(() => ClashDisplay.Current.Clash), Is.Null);
    }

    [Test]
    public void AChangeCopiesOnlyTheObjectThatChanged()
    {
        List<Guid> ids = OnRhino.Get(() => Enumerable.Range(0, 20).Select(i => Doc.Objects.AddBrep(Brep.CreateFromBox(Box(i * 2.0, 0, 0, i * 2.0 + 1, 1, 1)))).ToList());
        ClashObjectCache cache = new();
        OnRhino.Do(() => cache.Gather(Doc));
        Assert.That(OnRhino.Get(() => cache.Copied), Is.EqualTo(20));
        OnRhino.Do(() => Doc.Objects.Transform(ids[3], Transform.Translation(0, 3, 0), true));
        OnRhino.Do(() => cache.Gather(Doc));
        Assert.That(OnRhino.Get(() => cache.Copied), Is.EqualTo(1));
    }

    [Test]
    public void ScriptAddsATestWithItsSettings()
    {
        Type("_-ClashTests New Walls Yes 0.01 Yes 0.05 Wall _Enter _Enter _Enter _Enter _Enter");
        ClashTest test = OnRhino.Get(() => ClashTestStore.Load(Doc).Single());
        Assert.That(test.Name, Is.EqualTo("Walls"));
        Assert.That(test.Hard, Is.True);
        Assert.That(test.Tolerance, Is.EqualTo(0.01).Within(1e-9));
        Assert.That(test.Soft, Is.True);
        Assert.That(test.Clearance, Is.EqualTo(0.05).Within(1e-9));
        Assert.That(test.A.Types, Is.EqualTo(new[] { "Wall" }));
        Assert.That(test.Running, Is.False);
    }

    [Test]
    public void EscAtAQuestionOfANewTestAddsNothing()
    {
        TypeThenEscape("_-ClashTests New Walls Yes 0.01 Yes");
        Assert.That(OnRhino.Get(() => ClashTestStore.Load(Doc).Count), Is.Zero);
    }

    private static void WaitWhileChecking(Guid test)
    {
        for (int waited = 0; waited < 300 && OnRhino.Get(() => ClashService.IsChecking(Doc, test)); waited++)
        {
            Thread.Sleep(50);
        }
    }

    private static Clash Found(BoundingBox a, BoundingBox b) => Check(a, b, new ClashTest { Hard = true }).Single();

    private static List<Clash> Check(BoundingBox a, BoundingBox b, ClashTest test) =>
        OnRhino.Get(() => ClashFinder.Run(test, [Solid("Wall", a)], [Solid("Door", b)], Tolerance, CancellationToken.None));

    private static List<Clash> CheckDocument(ClashTest test) => OnRhino.Get(() =>
    {
        List<ClashObject> solids = [.. ClashObjects.Gather(Doc)];
        return ClashFinder.Run(test, solids, solids, Tolerance, CancellationToken.None);
    });

    private static ClashObject Solid(string type, BoundingBox box)
    {
        Brep brep = Brep.CreateFromBox(box);
        return new ClashObject(Guid.NewGuid(), type, type, "", "", [brep], brep.GetBoundingBox(true));
    }

    private static BoundingBox Box(double x1, double y1, double z1, double x2, double y2, double z2) =>
        new(new Point3d(x1, y1, z1), new Point3d(x2, y2, z2));

    private static Guid Box3(double x1, double y1, double z1, double x2, double y2, double z2) => OnRhino.Get(() =>
        Doc.Objects.AddBrep(Brep.CreateFromBox(Box(x1, y1, z1, x2, y2, z2))));
}
