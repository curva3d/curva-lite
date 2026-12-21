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
            // Above the cut and below the next level: the cut of floor 1 is at 1.4 and floor 2 starts at 3.
            Assert.That(LevelViews.Bands(Doc, view)![0].Low, Is.EqualTo(1.4 * Units.Of(Doc).Scale).Within(1e-6));
            Assert.That(LevelViews.Bands(Doc, view)![0].High, Is.EqualTo(3 * Units.Of(Doc).Scale).Within(1e-6));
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
    public void OutlinesStartOffAndShowForTheSelectedBuildingOrForAllWhenSwitchedOn()
    {
        Guid building = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Id);
        OnRhino.Do(() => LevelActions.SetBoundary(Doc, building, [new(0, 0, 0), new(5, 0, 0), new(5, 5, 0), new(0, 5, 0)]));
        OnRhino.Do(() =>
        {
            Assert.That(BuildingOutlines.ShowsAll(Doc), Is.False);
            BuildingOutlines.Chosen = null;
            Assert.That(BuildingOutlines.Lines(Doc), Is.Empty);
            BuildingOutlines.Chosen = building;
            Assert.That(BuildingOutlines.Lines(Doc).Single(), Has.Length.EqualTo(5));
            BuildingOutlines.Chosen = null;
            BuildingOutlines.ShowAll(Doc, true);
            Assert.That(BuildingOutlines.Lines(Doc), Has.Exactly(1).Items);
        });
    }
}
