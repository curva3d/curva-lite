using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Slabs, as docs/behaviour/09-slabs.md says: drawing and changing them.</summary>
public sealed class SlabTests : SlabsTest
{
    [Test]
    public void ARectangleLiesUnderTheConstructionPlaneOnItsOwnLayer()
    {
        Guid slab = default;
        OneAction(() => slab = Slab(1, 2, 7, 6));
        AssertBox(slab, new(1, 2, -Thick), new(7, 6, 0));
        AssertVolume(slab, 6 * 4 * Thick);
        Assert.That(Setting(slab, "style")!.GetValue<string>(), Is.EqualTo(Floor));
        Assert.That(LayerLines(slab).Select(l => Math.Round(l.PointAtStart.Z - LayerLines(slab).Max(m => m.PointAtStart.Z), 6)),
            Is.EquivalentTo(new[] { 0, -0.03 }), "between the three layers");
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(slab).Attributes.LayerIndex].FullPath), Is.EqualTo("Slabs"));
    }

    [Test]
    public void ThreePointsGiveATurnedRectangle()
    {
        Guid slab = default;
        OneAction(() => slab = Make("_-FloorSlab _3Point 0,0 3,4 -4,3 _Enter", ObjectKind.Slab));
        AssertVolume(slab, 5 * 5 * Thick);
        AssertBox(slab, new(-4, 0, -Thick), new(3, 7, 0));
    }

    [Test]
    public void ARectangleFollowsAConstructionPlaneThatIsTurnedAndRaised()
    {
        OnRhino.Do(() =>
        {
            Plane plane = new(new Point3d(0, 0, 3), Vector3d.ZAxis);
            plane.Rotate(Math.PI / 4, Vector3d.ZAxis);
            Doc.Views.ActiveView = View("Top");
            View("Top").ActiveViewport.SetConstructionPlane(plane);
        });
        Guid slab = Slab(0, 0, 2, 1);
        AssertVolume(slab, 2 * Thick);
        Assert.That((Box(slab).Min.Z, Box(slab).Max.Z), Is.EqualTo((3 - Thick, 3.0)).Within(1e-6));
        Assert.That(Box(slab).Max.Y, Is.EqualTo(3 / Math.Sqrt(2)).Within(1e-6));
    }

    [TestCase("Top", -Thick, 0)]
    [TestCase("Centre", -Thick / 2, Thick / 2)]
    [TestCase("Bottom", 0, Thick)]
    public void TheAlignmentSaysWhichPartLiesOnTheBoundary(string alignment, double low, double high)
    {
        Guid slab = Slab(0, 0, 4, 3, $"_Alignment _{alignment} _Elevation 0.5");
        AssertBox(slab, new(0, 0, 0.5 + low), new(4, 3, 0.5 + high));
        Assert.That(LayerLines(slab), Has.Length.EqualTo(2));
    }

    [Test]
    public void ACurveInsideAnotherGivesTwoSlabsThatOverlapAndNoHole()
    {
        Guid outer = Square(0, 0, 6, 6), inner = Square(2, 2, 4, 4);
        OneAction(() => Type($"_-FloorSlab _FromCurves _SelID {outer} _SelID {inner} _Enter _Enter"));
        AssertRight();
        Assert.That(Ids(ObjectKind.Slab).Select(s => Math.Round(Volume(s) / Thick, 5)), Is.EquivalentTo(new[] { 36.0, 4 }));
    }

    [Test]
    public void ClosedCurvesGiveSlabsAndTheRestIsSkippedWithOneMessage()
    {
        Guid bent = Closed(new(0, 0, 1), new(4, 0, 1), new(4, 2, 1), new(2, 2, 1), new(2, 4, 1), new(0, 4, 1));
        Guid square = Square(10, 0, 12, 2);
        Guid open = OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(0, 9, 0), new Point3d(4, 9, 0)));
        Guid circle = OnRhino.Get(() => Doc.Objects.AddCircle(new Circle(new Point3d(20, 0, 0), 1)));
        Guid tilted = Closed(new(0, 20, 0), new(4, 20, 1), new(4, 24, 1));
        Guid crossing = Closed(new(30, 0, 0), new(34, 4, 0), new(34, 0, 0), new(30, 4, 0));
        Guid[] all = [bent, square, open, circle, tilted, crossing];
        OneAction(() => Type($"_-FloorSlab _FromCurves {string.Join(" ", all.Select(c => $"_SelID {c}"))} _Enter _Enter"));
        // The last command was a redo, so ask again what it says.
        Type("_Undo");
        Type($"_-FloorSlab _FromCurves {string.Join(" ", all.Select(c => $"_SelID {c}"))} _Enter _Enter");
        AssertRight();
        Assert.That(Ids(ObjectKind.Slab).Select(s => Math.Round(Volume(s) / Thick, 5)), Is.EquivalentTo(new[] { 12.0, 4, 8.24621 }));
        Assert.That(Ids(ObjectKind.Slab).Select(s => Math.Round(Box(s).Max.Z, 5)), Is.EquivalentTo(new[] { 1.0, 0, 1 }));
        Assert.That(all.All(Exists), "the curves stay");
        Assert.That(History, Does.Contain(
            "Skipped: 1 curve that is not closed; 1 curve with arcs, as slabs have straight edges."));
        Assert.That(History, Does.Contain("cross"));
    }

    [Test]
    public void LevelSurfacesGiveSlabsWithTheirHoles()
    {
        Guid[] surfaces = OnRhino.Get(() =>
        {
            static Curve Around(double x1, double y1, double x2, double y2) =>
                new Rectangle3d(new Plane(new Point3d(0, 0, 2), Vector3d.ZAxis), new Interval(x1, x2), new Interval(y1, y2)).ToNurbsCurve();
            Brep holed = Brep.CreatePlanarBreps([Around(0, 0, 6, 4), Around(1, 1, 2, 2), Around(3, 1, 5, 3)], 0.001)[0];
            Brep round = Brep.CreatePlanarBreps(new Circle(new Point3d(20, 0, 2), 1).ToNurbsCurve(), 0.001)[0];
            PlaneSurface upright = new(Plane.WorldZX, new Interval(0, 1), new Interval(0, 1));
            return new[] { Doc.Objects.AddBrep(holed), Doc.Objects.AddBrep(round), Doc.Objects.AddSurface(upright) };
        });
        Type($"_-FloorSlab _FromSurface {string.Join(" ", surfaces.Select(c => $"_SelID {c}"))} _Enter _Enter");
        AssertRight();
        Guid slab = Ids(ObjectKind.Slab).Single();
        Assert.That(Corners(slab), Has.Length.EqualTo(3));
        AssertVolume(slab, (24 - 1 - 4) * Thick);
        Assert.That(Box(slab).Max.Z, Is.EqualTo(2).Within(1e-6));
        Assert.That(surfaces.All(Exists), "the surfaces stay");
        Assert.That(History, Does.Contain("1 surface with arcs, as slabs have straight edges").And.Contain("1 surface that is not flat, or upright"));
    }

    [Test]
    public void ASlopedSurfaceAndASlopedCurveGiveSlopedSlabs()
    {
        // 4 m by 3 m seen from above, rising 2 m.
        Point3d[] corners = [new(0, 0, 1), new(4, 0, 3), new(4, 3, 3), new(0, 3, 1)];
        Guid surface = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromCornerPoints(corners[0], corners[1], corners[2], corners[3], 0.001)));
        Type($"_-FloorSlab _FromSurface _SelID {surface} _Enter _Enter");
        AssertRight();
        Guid first = Ids(ObjectKind.Slab).Single();
        double along = 3 * Math.Sqrt(20);
        AssertVolume(first, along * Thick);
        Assert.That(Box(first).Max.Z, Is.EqualTo(3).Within(1e-6));
        Assert.That(Box(first).Min.Z, Is.EqualTo(1 - (Thick * Math.Sqrt(20) / 4)).Within(1e-6));
        Guid curve = Closed([.. corners.Select(p => p + new Vector3d(10, 0, 0))]);
        Type($"_-FloorSlab _FromCurves _SelID {curve} _Enter _Enter");
        AssertRight();
        Assert.That(Ids(ObjectKind.Slab), Has.Length.EqualTo(2));
        Assert.That(Ids(ObjectKind.Slab).Select(s => Math.Round(Box(s).Max.Z, 5)), Is.All.EqualTo(3.0));
        Assert.That(Exists(surface) && Exists(curve), "the sources stay");
    }

    [Test]
    public void AreasAreAddedAndSubtracted()
    {
        Guid slab = Slab(0, 0, 6, 4);
        Guid hole = Square(2, 1, 3, 2, 5), edge = Square(5, 3, 7, 5), balcony = Square(1, -2, 3, 1);
        OneAction(() => Area("SlabSubtract", slab, hole));
        Assert.That(Corners(slab), Has.Length.EqualTo(2));
        AssertVolume(slab, 23 * Thick);
        OneAction(() => Area("SlabSubtract", slab, edge));
        Assert.That(Corners(slab)[0], Has.Length.EqualTo(6));
        AssertVolume(slab, 22 * Thick);
        OneAction(() => Area("SlabAdd", slab, balcony));
        AssertVolume(slab, 26 * Thick);
        Assert.That(new[] { hole, edge, balcony }.All(Exists), "the curves stay");
        // Filling the hole takes it away. A slab that is selected already is the one that is meant.
        Select(slab);
        OneAction(() => Type($"_-SlabAdd _SelID {hole} _Enter"));
        Assert.That(Corners(slab), Has.Length.EqualTo(1));
        AssertVolume(slab, 27 * Thick);
        Assert.That(LayerLines(slab), Has.Length.EqualTo(2));
    }

    /// <summary>The slab lies on the construction plane, so a height that was typed with the points is lost.</summary>
    [Test]
    public void PointsAtAnotherHeightGiveAMessage()
    {
        const string Said = "at another height than the construction plane";
        Guid slab = Make("_-FloorSlab 0,0,3 4,3,3 _Enter", ObjectKind.Slab);
        Assert.That(History, Does.Contain(Said));
        AssertBox(slab, new(0, 0, -Thick), new(4, 3, 0));
        Slab(5, 0, 9, 3);
        Assert.That(History, Does.Not.Contain(Said));
    }

    [Test]
    public void AddingWhatTheSlabCoversAlreadySaysSo()
    {
        Guid slab = Slab(0, 0, 6, 4), inside = Square(2, 1, 3, 2);
        string before = State();
        Area("SlabAdd", slab, inside);
        Assert.That(History, Does.Contain("covers all of this already"));
        Assert.That(State(), Is.EqualTo(before));
    }

    /// <summary>Rhino's menu of what is under the cursor shows only the start of a name.</summary>
    [Test]
    public void TheNameOfABlockStartsWithWhatItIs()
    {
        Guid slab = Slab(0, 0, 4, 3), wall = Wall(0, 0, 4, 0);
        string[] names = OnRhino.Get(() => new[] { slab, wall }.Select(id => ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.Name).ToArray());
        Assert.That(names[0], Does.StartWith("Slab - "));
        Assert.That(names[1], Does.StartWith("Wall - "));
    }

    [Test]
    public void ASlabWithoutAnAreaIsRefused()
    {
        string before = State();
        Type("_-FloorSlab 1,1 1,5 _Enter");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("slab"));
    }

    [Test]
    public void ASlabWithAHoleShowsCornersOfItsOuterRingAndEachHole()
    {
        Guid slab = WithHole();
        Select(slab);
        Handle[] points = OnRhino.Get(() => Handles.Shown(Doc));
        Assert.That(points.Count(p => p.Kind == HandleKind.SlabCorner && p.Corner.Ring == 0), Is.EqualTo(4), History);
        Assert.That(points.Count(p => p.Kind == HandleKind.SlabCorner && p.Corner.Ring == 1), Is.EqualTo(4), History);
    }

    [Test]
    public void EachCornerCanBeDragged()
    {
        Guid slab = WithHole();
        Select(slab);
        Handle[] points = OnRhino.Get(() => Handles.Shown(Doc));
        Assert.That(points.Select(p => p.Name), Is.EqualTo(new[]
        {
            "Corner1", "Corner2", "Corner3", "Corner4", "Hole1Corner1", "Hole1Corner2", "Hole1Corner3", "Hole1Corner4",
        }));
        Handle far = points.Single(p => p.Corner.Ring == 0 && p.Place.DistanceTo(new Point3d(6, 4, 0)) < 1e-6);
        OneAction(() => Type($"_MoveObjectPoint _{far.Name} 8,4"));
        AssertVolume(slab, (24 + 4 - 1) * Thick);
        Handle inner = OnRhino.Get(() => Handles.Shown(Doc).Single(p => p.Corner.Ring == 1 && p.Place.DistanceTo(new Point3d(3, 2, 0)) < 1e-6));
        OneAction(() => Type($"_MoveObjectPoint _{inner.Name} 4,2"));
        AssertVolume(slab, (28 - 1.5) * Thick);
        // Outside the boundary there is nothing to take a hole from.
        string before = State();
        Type($"_MoveObjectPoint _{inner.Name} 4,9");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void ACornerCanBeDraggedWithTheMouse()
    {
        Guid slab = Slab(0, 0, 6, 4);
        OnRhino.Do(() =>
        {
            Doc.Views.ActiveView = View("Top");
            View("Top").Maximized = true;
            View("Top").ActiveViewport.ZoomBoundingBox(new BoundingBox(-2, -3, 0, 9, 7, 1));
            Rhino.ApplicationSettings.ModelAidSettings.GridSnap = false;
            Rhino.ApplicationSettings.ModelAidSettings.Osnap = false;
            Rhino.ApplicationSettings.ModelAidSettings.Ortho = false;
        });
        Select(slab);
        Rhino.Display.RhinoView view = OnRhino.Get(() => View("Top"));
        OneAction(() => MouseMessages.Drag(
            view, MouseMessages.Pixel(view, new Point3d(6, 4, 0)), MouseMessages.Pixel(view, new Point3d(8, 4, 0))));
        Assert.That(Volume(slab), Is.EqualTo(28 * Thick).Within(0.2));
    }

    [TestCase("_Move 0,0 10,3,2", TestName = "MovingASlab")]
    [TestCase("_Rotate 0,0 37", TestName = "RotatingASlab")]
    [TestCase("_Mirror _Copy=_No 0,5 7,6", TestName = "MirroringASlab")]
    public void Moved(string command)
    {
        Guid slab = WithHole();
        Select(slab);
        OneAction(() => Type(command));
        AssertVolume(slab, 23 * Thick);
        Assert.That(Corners(slab), Has.Length.EqualTo(2));
    }

    [Test]
    public void ACopyHasItsOwnHole()
    {
        Guid slab = WithHole();
        Select(slab);
        OneAction(() => Type("_Copy 0,0 10,3 _Enter"));
        Guid copy = Ids(ObjectKind.Slab).Single(s => s != slab);
        Area("SlabAdd", copy, Square(12, 4, 13, 5));
        AssertRight();
        AssertVolume(copy, 24 * Thick);
        AssertVolume(slab, 23 * Thick);
    }

    [Test]
    public void ScalingChangesTheBoundaryAndNotTheThickness()
    {
        Guid slab = WithHole();
        Select(slab);
        OneAction(() => Type("_Scale 0,0,0 2"));
        AssertVolume(slab, 23 * 4 * Thick);
        OneAction(() => Type("_Scale1D 0,0,0 0.5 1,0,0"));
        AssertVolume(slab, 23 * 2 * Thick);
    }

    [Test]
    public void TiltingIsPutBackAndExplodingLeavesASolid()
    {
        Guid slab = WithHole();
        string before = State();
        Select(slab);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("stay upright"));
        Select(slab);
        OneAction(() => Type("_Explode"));
        Assert.That(Ids(ObjectKind.Slab), Is.Empty);
        double[] left = OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Brep).Select(o => ((Brep)o.Geometry).GetVolume()).ToArray());
        Assert.That(left, Is.EqualTo(new[] { 23 * Thick }).Within(1e-5));
    }

    [Test]
    public void ThePanelChangesSlabsAndShowsTheirSizes()
    {
        Guid[] slabs = [WithHole(), Slab(10, 0, 16, 4)];
        Assert.That(Shown([slabs[0]], "thickness"), Does.StartWith("0.29"));
        Assert.That(Shown([slabs[0]], "area"), Is.EqualTo("23 m²"));
        Assert.That(Shown([slabs[0]], "volume"), Is.EqualTo("6.67 m³"));
        Assert.That(Shown(slabs, "area"), Is.EqualTo("Varies"));
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Slab);
            page.Show(Doc, slabs);
            Assert.That(new[] { "thickness", "area", "volume" }.Select(k => page.Settings.Control(k)), Is.All.InstanceOf<Label>(), "they cannot be typed");
        });
        OneAction(() => Change(slabs, "style", Concrete));
        Assert.That(Shown([slabs[0]], "thickness"), Does.StartWith("0.2"));
        AssertVolume(slabs[1], 24 * 0.2);
        OneAction(() => Change(slabs, "alignment", "Centre"));
        Assert.That(slabs.Select(s => Box(s).Max.Z), Is.All.EqualTo(0.1).Within(1e-6));
        OneAction(() => Change(slabs, "elevation", "3"));
        Assert.That(slabs.Select(s => Box(s).Max.Z), Is.All.EqualTo(3.1).Within(1e-6));
        OneAction(() => Change(slabs, "link_to_level", "No"));
        OneAction(() => Change(slabs, "name", "Ground floor"));
        Assert.That(Shown(slabs, "name"), Is.EqualTo("Ground floor"));
        // Millimetres show the same sizes in their own unit.
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, true));
        OnRhino.WaitUntilIdle();
        Assert.That(Shown([slabs[0]], "area"), Is.EqualTo("23 m²"));
    }

    [Test]
    public void ItWorksWithThePanelOpen()
    {
        OneAction(() => Type("_FloorSlab 0,0 6,4 _Enter"));
        AssertVolume(Ids(ObjectKind.Slab).Single(), 24 * Thick);
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
        Type("_FloorSlab 0,0 _Enter");
        Type("_FloorSlab _Enter");
        AssertRight();
        Assert.That(Ids(ObjectKind.Slab), Has.Length.EqualTo(1));
    }

    [Test]
    public void ThePreviewShowsTheSlabsOfThePickedCurves()
    {
        Select(Square(0, 0, 4, 3), Closed(new(30, 0, 0), new(34, 4, 0), new(34, 0, 0), new(30, 4, 0)));
        OnRhino.Do(() =>
        {
            using ObjectPrompt ask = new(Doc, ObjectKind.Slab, Rhino.Commands.RunMode.Scripted);
            ObjectsFromAreas picking = new(ask, ObjectKind.Slab, false);
            picking.ShowSelected();
            Assert.That(ask.Preview.Last!.Objects, Has.Length.EqualTo(1), "the one that crosses itself does not count");
            Assert.That(ask.Preview.Last.Objects[0].Lines, Is.Not.Empty);
            Doc.Objects.UnselectAll();
            picking.ShowSelected();
            Assert.That(ask.Preview.Last!.Objects, Is.Empty);
            Assert.That(ask.Model.Objects, Is.Empty);
        });
    }

    [Test]
    public void StylesAreMadeChangedAndDeletedInTheSameWindowAsThoseOfWalls()
    {
        Guid slab = Slab(0, 0, 6, 4);
        Guid wall = Wall(0, 10, 4, 10);
        OneAction(() => InWindow(w =>
        {
            Assert.That(w.Title, Is.EqualTo("Slab styles"));
            Assert.That(w.Chosen!.Name, Is.EqualTo(Floor));
            w.Duplicate();
            w.MoveLayer(0, 1);
        }));
        string[] Names() => OnRhino.Get(() => StyleStore.Of(Doc, ObjectKind.Slab).Select(s => s.Name).ToArray());
        Assert.That(Names(), Has.Length.EqualTo(3).And.Contains(Floor).And.Contains(Concrete));
        LayerStyle thin = new("Thin", null, [new("Screed", 0.05, "finish"), new("Slab", 0.1, "core")]);
        OneAction(() => Set(slab, "style", Concrete));
        OneAction(() => Edit(Edits.ChangeStyle(Concrete, thin, ObjectKind.Slab)));
        AssertVolume(slab, 24 * 0.15);
        Assert.That(LayerLines(slab), Has.Length.EqualTo(1));
        Assert.That(Setting(slab, "style")!.GetValue<string>(), Is.EqualTo("Thin"));
        AssertVolume(wall, FourMetreWall);
        Assert.That(OnRhino.Get(() => StyleStore.Of(Doc).Count), Is.EqualTo(3), "the wall styles stay");
        InWindow(w =>
        {
            w.Select("Thin");
            w.Delete();
        });
        Assert.That(Names(), Has.Length.EqualTo(3).And.Contains("Thin"), "a style that a slab has cannot be deleted");
        Type("_-SlabStyles");
        Assert.That(History, Does.Contain("Thin: 0.15 m").And.Not.Contain("Generic"));
    }

    [Test]
    public void TheLayerWindowOfASlabHasNoInside() => InWindow(dialog => Assert.That(
        dialog.Children.OfType<Eto.Forms.Label>().Where(l => l.Visible).Select(l => l.Text), Has.None.EqualTo("Inside")));

    /// <summary>Use the window as the command does, without showing it.</summary>
    private static void InWindow(Action<StylesDialog> use) => OnRhino.Do(() =>
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(Doc))
        {
            draft = new StyleDraft(Models.For(Doc), preview, ObjectKind.Slab);
            using StylesDialog dialog = new(Doc, draft);
            use(dialog);
        }
        if (draft.Edits.Count > 0)
        {
            Edit([.. draft.Edits]);
        }
    });

    private static void Change(Guid[] ids, string key, string typed) => PanelTests.Change(ObjectKind.Slab, ids, key, typed);

    private static string Shown(Guid[] ids, string key) => PanelTests.Shown(ObjectKind.Slab, ids, key);
}
