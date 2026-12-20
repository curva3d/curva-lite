using CurvaLite.Commands;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.Display;

namespace CurvaLite.Tests;

/// <summary>The set-level-view command: the names of levels, the floor plan with its cut, and the way back to the model.</summary>
public sealed class SetLevelViewTests : LevelsTest
{
    [Test]
    public void ALevelIsFoundByItsNamesAndSaysWhyNot()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        FileLevels levels = OnRhino.Get(() => LevelStore.Of(Doc));
        Assert.That(LevelNames.Find(levels, " building ", "floor 2", out string? problem), Is.Not.Null);
        Assert.That(problem, Is.Null);
        Assert.That(LevelNames.Find(levels, "Annex", "Floor 1", out string? noBuilding), Is.Null);
        Assert.That(noBuilding, Does.Contain("no building named Annex"));
        Assert.That(LevelNames.Find(levels, "Building", "Roof", out string? noLevel), Is.Null);
        Assert.That(noLevel, Does.Contain("no level named Roof"));
    }

    [Test]
    public void AScriptNamesABuildingAndALevelWithSpaces()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Type("Building", r => r.Name = "Main House");
        Type("_-SetLevelView Level \"Main House\" \"Floor 2\"");
        OnRhino.Do(() =>
        {
            RhinoViewport viewport = Doc.Views.ActiveView.ActiveViewport;
            LevelPlace place = LevelNames.Find(LevelStore.Of(Doc), "Main House", "Floor 2", out _)!;
            Assert.That(LevelViews.Cut(Doc, viewport)?.Id, Is.EqualTo(place.Id));
            Assert.That(LevelViews.IsPlan(viewport), Is.True);
        });
        Type("_-SetLevelView Model");
        Assert.That(OnRhino.Get(() => LevelViews.Cut(Doc, Doc.Views.ActiveView.ActiveViewport)), Is.Null);
    }

    [Test]
    public void TheListsGiveTheBuildingThenTheLevelAsPlainNames()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        Type("Building", r => r.Name = "Main House");
        OnRhino.Do(() =>
        {
            FileLevels levels = LevelStore.Of(Doc);
            List<string> shown = [];
            LevelPlace? picked = SetLevelViewCommand.PickFromLists(levels, (title, items) =>
            {
                shown.Add($"{title}: {string.Join(", ", items)}");
                return title == "Building" ? "Main House" : "Floor 2";
            });
            Assert.That(shown, Is.EqualTo(new[] { "Building: Main House", "Level: Floor 1, Floor 2" }));
            Assert.That(picked, Is.EqualTo(LevelNames.Find(levels, "Main House", "Floor 2", out _)));
            Assert.That(SetLevelViewCommand.PickFromLists(levels, (_, _) => null), Is.Null, "a cancelled list picks nothing");
        });
    }

    [Test]
    public void ALevelMakesAFloorPlanWithItsCutAndModelGoesBack()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        OnRhino.Do(() =>
        {
            RhinoView view = Doc.Views.ActiveView;
            LevelPlace place = LevelNames.Find(LevelStore.Of(Doc), "Building", "Floor 2", out _)!;
            SetLevelViewCommand.Show(Doc, view, place);
            RhinoViewport viewport = view.ActiveViewport;
            Assert.That(LevelViews.Cut(Doc, viewport)?.Id, Is.EqualTo(place.Id));
            Assert.That(LevelViews.IsPlan(viewport), Is.True);
            Assert.That(LevelViews.Current(Doc, viewport)?.Id, Is.EqualTo(place.Id));

            SetLevelViewCommand.Model(Doc, view);
            Assert.That(LevelViews.Cut(Doc, viewport), Is.Null);
            Assert.That(LevelViews.IsPlan(viewport), Is.False);
        });
    }
}
