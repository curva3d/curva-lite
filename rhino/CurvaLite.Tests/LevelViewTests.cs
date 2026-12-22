using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Floor and ceiling plans, the same levels in all views, and level states (docs/behaviour/44).</summary>
public sealed class LevelViewTests : LevelsTest
{
    private static Guid Floor() => OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[0].Id);

    private static bool Hides(string view, Guid level) => OnRhino.Get(() => LevelViews.IsHidden(View(view).ActiveViewport, level));

    [Test]
    public void AlignAFloorPlanLooksFromAboveWithTheCutAndKeepsTheDisplayModeAndTheZoom()
    {
        Wall(0, 0, 4, 0);
        Activate("Front");
        string mode = OnRhino.Get(() => View("Front").ActiveViewport.DisplayMode.EnglishName);
        On("Floor 1", (p, _) => p.AlignFloorPlan());
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            Assert.That(LevelViews.IsPlan(view), Is.True);
            Assert.That(view.Name, Is.EqualTo("Top - Floor 1"));
            Assert.That(view.DisplayMode.EnglishName, Is.EqualTo(mode));
            Assert.That(LevelViews.Cut(Doc, view)?.Id, Is.EqualTo(Floor()));
        });
    }

    [Test]
    public void TheConstructionPlaneButtonMovesThePlaneAndNothingElse()
    {
        Activate("Front");
        Type("Floor 1", r => r.Elevation = "2");
        string mode = OnRhino.Get(() => View("Front").ActiveViewport.DisplayMode.EnglishName);
        On("Floor 1", (p, _) => p.SetPlane());
        Assert.That(PlaneOf("Front"), Is.EqualTo(2).Within(1e-9));
        Assert.That(CutOf("Front"), Is.Null);
        OnRhino.Do(() => Assert.That(Doc.Views.ActiveView.ActiveViewport.DisplayMode.EnglishName, Is.EqualTo(mode)));
    }

    [Test]
    public void ACeilingPlanLooksUpAtWhatIsAboveTheCutAndTheCutGoingGivesThePlainNameBack()
    {
        Wall(0, 0, 4, 0);
        On("Floor 1", (p, _) => p.AddLevel());
        Activate("Top");
        string said = "";
        On("Floor 1", (p, _) =>
        {
            p.SetCeilingPlan();
            said = p.Message;
        });
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            Assert.That(LevelViews.IsCeiling(view), Is.True, said);
            Assert.That(Math.Abs(view.CameraDirection.Z), Is.GreaterThan(0.9), "it looks along the height");
            Assert.That(view.Name, Is.EqualTo("Ceiling - Floor 1"));
            Assert.That(LevelViews.Bands(Doc, view), Has.Length.EqualTo(1));
            // From the cut of floor 1, at 1.4, upwards without an end: the floors above are not hidden.
            Assert.That(LevelViews.Bands(Doc, view)![0].Low, Is.EqualTo(1.4 * Units.Of(Doc).Scale).Within(1e-6));
            Assert.That(LevelViews.Bands(Doc, view)![0].High, Is.Null);
        });
        On("Floor 1", (p, _) => p.ShowAll());
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            Assert.That(LevelViews.IsCeiling(view), Is.False);
            Assert.That(view.Name, Is.EqualTo("Top Reflected"));
            Assert.That(LevelViews.Bands(Doc, view), Is.Null, "nothing is cut");
        });
    }

    [Test]
    public void TheSameLevelsInAllViewsHidesInEveryModelViewExceptACeilingView()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Guid second = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[1].Id);
        Activate("Top");
        InPanel(p => p.ToggleAllViews());
        InPanel(p => p.ToggleAllViews());
        Assert.That(OnRhino.Get(() => LevelStates.IsForAllViews(Doc)), Is.False, "it starts off and two clicks give that again");
        Activate("Top");
        OnRhino.Do(() => LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.Hide(second)));
        Assert.That(Hides("Front", second), Is.False, "off: only the active view");
        InPanel(p => p.ToggleAllViews());
        Assert.That(OnRhino.Get(() => LevelStates.IsForAllViews(Doc)));
        Assert.That(Hides("Front", second), "turning it on gives the others what the active view has");
        OnRhino.Do(() => LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.Show(second)));
        Assert.That(Hides("Front", second), Is.False);
        OnRhino.Do(() => LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.Hide(second)));
        Assert.That(Hides("Perspective", second));
        OnRhino.Do(() => LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.Show(second)));
    }

    [Test]
    public void ALevelStateKeepsWhatIsHiddenAndLoadingBringsItBack()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Guid second = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[1].Id);
        Activate("Top");
        OnRhino.Do(() =>
        {
            using LevelStatesDialog window = new(Doc);
            Assert.That(window.Names, Is.Empty, "the list starts empty");
            Assert.That(window.CanUse, Is.False, "Load and Delete are grey until a state is selected");
            LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.Hide(second));
            window.New();
            window.New();
            Assert.That(window.Names, Is.EqualTo(new[] { "Level state 01", "Level state 02" }));
            LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.ShowAll());
            Assert.That(LevelViews.IsHidden(View("Top").ActiveViewport, second), Is.False);
            window.Select("Level state 01");
            Assert.That(window.CanUse);
            window.LoadChosen();
            Assert.That(LevelViews.IsHidden(View("Top").ActiveViewport, second), "hidden again");
            window.Type("Level state 02");
            Assert.That(window.Message, Does.Contain("already"), "two states cannot have one name");
            window.Type("Hidden upper floor");
            window.Delete();
            Assert.That(window.Names, Is.EqualTo(new[] { "Level state 02" }));
            Assert.That(LevelViews.IsHidden(View("Top").ActiveViewport, second), "deleting changes no view");
        });
        // A new state in a fresh dialog goes on from the names that are there, and the list is in the file.
        OnRhino.Do(() =>
        {
            using LevelStatesDialog again = new(Doc);
            Assert.That(again.Names, Is.EqualTo(new[] { "Level state 02" }));
            again.New();
            Assert.That(again.Names, Is.EqualTo(new[] { "Level state 02", "Level state 01" }));
        });
    }

    [Test]
    public void ALevelThatIsGoneIsLeftOutOfAStateAndOneThatIsNewShows()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Guid second = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[1].Id);
        Activate("Top");
        OnRhino.Do(() =>
        {
            LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.Hide(second));
            using LevelStatesDialog window = new(Doc);
            window.New();
            window.Select("Level state 01");
            LevelStore.Edit(Doc, LevelEdits.DeleteLevel(second));
            window.LoadChosen();
            Assert.That(LevelViews.Seen(View("Top").ActiveViewport).Hidden, Is.Empty);
        });
    }

    [Test]
    public void ASurroundingsRowAppearsWithAnOutlineAndHidesTheOutside()
    {
        Guid building = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Id);
        InPanel(p => Assert.That(p.Rows.Any(r => r.IsSurroundings), Is.False, "no outline, no row"));
        OnRhino.Do(() => LevelActions.SetBoundary(Doc, building, [new(0, 0, 0), new(5, 0, 0), new(5, 5, 0), new(0, 5, 0)]));
        Activate("Top");
        InPanel(p =>
        {
            Assert.That(p.Rows[0].IsSurroundings);
            Assert.That(p.Rows[0].Name, Is.EqualTo("Surroundings"));
            p.Rows[0].Visible = false;
        });
        Assert.That(OnRhino.Get(() => LevelViews.IsOutsideHidden(View("Top").ActiveViewport)));
    }

    [Test]
    public void OutlinesStartOnAndShowForTheSelectedBuildingAloneWhenSwitchedOff()
    {
        Guid building = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Id);
        OnRhino.Do(() => LevelActions.SetBoundary(Doc, building, [new(0, 0, 0), new(5, 0, 0), new(5, 5, 0), new(0, 5, 0)]));
        OnRhino.Do(() =>
        {
            Assert.That(BuildingOutlines.ShowsAll(Doc));
            BuildingOutlines.Chosen = null;
            Assert.That(BuildingOutlines.Lines(Doc).Single(), Has.Length.EqualTo(5));
            BuildingOutlines.ShowAll(Doc, false);
            Assert.That(BuildingOutlines.Lines(Doc), Is.Empty);
            BuildingOutlines.Chosen = building;
            Assert.That(BuildingOutlines.Lines(Doc).Single(), Has.Length.EqualTo(5));
            BuildingOutlines.Chosen = null;
            BuildingOutlines.ShowAll(Doc, true);
        });
    }

    [Test]
    public void TheSwitchOfARowIsForThatRowAndALevelThenCoversUpToItsFirstSubLevel()
    {
        On("Floor 1", (p, _) => p.AddSubLevel());
        Activate("Top");
        Guid sub = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels.First(l => l.Parent is not null).Id);
        Guid ground = Floor();
        OnRhino.Do(() => LevelViews.Edit(Doc, View("Top").ActiveViewport, ViewEdits.Hide(ground)));
        Assert.That(Hides("Top", ground));
        Assert.That(Hides("Top", sub), Is.False, "the sub-level keeps its own switch");
    }

    [Test]
    public void TheReferencePlanOfALevelShowsWhatItsCutPlaneCutsAndTakesItsSubLevelsAlong()
    {
        // Higher than the cut planes of the level and its sub-level.
        OnRhino.Do(() => Doc.Objects.AddBox(new Box(new BoundingBox(1, 1, 0, 2, 2, 3))));
        On("Floor 1", (p, _) => p.AddSubLevel());
        Activate("Top");
        Guid ground = Floor();
        Guid sub = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels.First(l => l.Parent is not null).Id);
        Assert.That(OnRhino.Get(() => ReferencePlans.Of(View("Top").ActiveViewport)), Is.Empty, "off at the start");
        On("Floor 1", (p, _) => p.ToggleReference());
        Assert.That(OnRhino.Get(() => ReferencePlans.Of(View("Top").ActiveViewport)), Is.EquivalentTo(new[] { ground, sub }));
        double scale = OnRhino.Get(() => Units.Of(Doc).Scale);
        OnRhino.Do(() =>
        {
            Polyline[] cut = ReferencePlans.Cut(Doc, ground, 0.5 * scale);
            Assert.That(cut, Has.Length.EqualTo(1), "the box is cut once");
            Assert.That(ReferencePlans.Cut(Doc, ground, 5 * scale), Is.Empty);
            Assert.That(ReferencePlans.SnapPoints(Doc, View("Top").ActiveViewport), Has.Length.AtLeast(4), "its corners can be snapped to by our commands");
        });
        On("Floor 1", (p, _) => p.ToggleReference());
        Assert.That(OnRhino.Get(() => ReferencePlans.Of(View("Top").ActiveViewport)), Is.Empty);
    }

    [Test]
    public void AnOutlineFromACurveIsACopyAndDoesNotFollowItsCurve()
    {
        Guid building = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Id);
        Guid curve = OnRhino.Get(() => Doc.Objects.AddPolyline(new Polyline([new(0, 0, 0), new(5, 0, 0), new(5, 5, 0), new(0, 5, 0), new(0, 0, 0)])));
        OnRhino.Do(() => LevelActions.SetFromCurve(Doc, building, ((Rhino.DocObjects.CurveObject)Doc.Objects.FindId(curve)).CurveGeometry));
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Boundary!.Length), Is.EqualTo(4));
        OnRhino.Do(() => Doc.Objects.Transform(curve, Transform.Translation(10, 0, 0), true));
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Boundary![0][0]), Is.EqualTo(0).Within(1e-9));
    }

    [Test]
    public void TheCutOfEachLevelIsKeptAndAfterAChangeTheOldOneShowsUntilItIsMadeAgain()
    {
        OnRhino.Do(() => Doc.Objects.AddBox(new Box(new BoundingBox(1, 1, 0, 2, 2, 3))));
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        OnRhino.Do(() =>
        {
            int before = ReferencePlans.Cuts;
            Polyline[] first = ReferencePlans.Cut(Doc, a, 0.5);
            _ = ReferencePlans.Cut(Doc, b, 1.5);
            Assert.That(ReferencePlans.Cuts - before, Is.EqualTo(2));
            Assert.That(ReferencePlans.Cut(Doc, a, 0.5), Is.SameAs(first), "two levels do not push each other out");
            _ = ReferencePlans.Cut(Doc, b, 1.5);
            Assert.That(ReferencePlans.Cuts - before, Is.EqualTo(2), "nothing is cut again while nothing changes");
            Doc.Objects.AddBox(new Box(new BoundingBox(5, 5, 0, 6, 6, 3)));
            Assert.That(ReferencePlans.Seen(Doc, a, 0.5), Is.SameAs(first), "after a change the old cut is drawn");
            _ = ReferencePlans.Seen(Doc, b, 1.5);
            Assert.That(ReferencePlans.Cuts - before, Is.EqualTo(2), "a drag does not cut at every frame");
            ReferencePlans.Renew();
            Assert.That(ReferencePlans.Cuts - before, Is.EqualTo(4), "both are made again at the quiet moment");
            Assert.That(ReferencePlans.Seen(Doc, a, 0.5), Has.Length.EqualTo(2));
            Assert.That(ReferencePlans.Cuts - before, Is.EqualTo(4));
        });
    }

    [Test]
    public void TheOutlinesAreWorkedOutAgainOnlyWhenWhatTheyDependOnChanges()
    {
        Guid building = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Id);
        OnRhino.Do(() => LevelActions.SetBoundary(Doc, building, [new(0, 0, 0), new(5, 0, 0), new(5, 5, 0), new(0, 5, 0)]));
        OnRhino.Do(() =>
        {
            IReadOnlyList<Point3d[]> first = BuildingOutlines.Lines(Doc);
            Assert.That(BuildingOutlines.Lines(Doc), Is.SameAs(first));
            BuildingOutlines.ShowAll(Doc, false);
            Assert.That(BuildingOutlines.Lines(Doc), Is.Empty);
            BuildingOutlines.ShowAll(Doc, true);
            Assert.That(BuildingOutlines.Lines(Doc), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void AViewThatHasACutOfItsOwnKeepsItWhenTheSameLevelsInAllViewsIsOn()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Guid[] levels = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels.Select(l => l.Id).ToArray());
        OnRhino.Do(() =>
        {
            LevelViews.SetCut(View("Top").ActiveViewport, levels[0]);
            LevelViews.SetCut(View("Front").ActiveViewport, levels[1]);
            LevelStates.SetForAllViews(Doc, true, View("Top").ActiveViewport);
            Assert.That(LevelViews.Cut(Doc, View("Front").ActiveViewport)?.Id, Is.EqualTo(levels[1]), "a floor plan keeps its level");
            Assert.That(LevelViews.Cut(Doc, View("Right").ActiveViewport)?.Id, Is.EqualTo(levels[0]), "a view without a cut gets it");
        });
    }

    [Test]
    public void LevelStatesThatCannotBeReadAreNotWrittenOver()
    {
        OnRhino.Do(() =>
        {
            Doc.Strings.SetString("CurvaLiteLevelStates", "not a list");
            Assert.That(LevelStates.Unreadable(Doc));
            Assert.That((Action)(() => { _ = LevelStates.New(Doc, View("Top").ActiveViewport); }), Throws.TypeOf<CoreException>());
            Assert.That((Action)(() => { LevelStates.Delete(Doc, "Level state 01"); }), Throws.TypeOf<CoreException>());
            Assert.That(Doc.Strings.GetValue("CurvaLiteLevelStates"), Is.EqualTo("not a list"));
            Doc.Strings.SetString("CurvaLiteLevelStates", "");
            Assert.That(LevelStates.Unreadable(Doc), Is.False);
        });
    }
}
