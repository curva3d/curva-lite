using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Drawing guides, what lies on them and what moving them does.</summary>
public sealed class GuideTests : GuidesTest
{
    [Test]
    public void GuidesCountTheirLabelsOnAndLieOnTheirOwnLayer()
    {
        Guid[] before = Ids(ObjectKind.Guide);
        OneAction(() => Type("_-Guide 0,0 0,10 5,0 5,10 _Enter"));
        Guid[] made = [.. Ids(ObjectKind.Guide).Except(before)];
        Assert.That(made.Select(GuideLabelOf), Is.EquivalentTo(new[] { "G1", "G2" }));
        Guid typed = Guide(10, 0, 10, 10, "_Label=A");
        Assert.That(GuideLabelOf(typed), Is.EqualTo("A"));
        Assert.That(GuideLabelOf(Guide(15, 0, 15, 10)), Is.EqualTo("G3"), "the next free one after the last that counted on");
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(typed).Attributes.LayerIndex].Name), Is.EqualTo("Guides"));
        Assert.That(Box(typed).Max.Y, Is.GreaterThan(10.2), "with a label beyond the end");
    }

    [Test]
    public void ThePlaneOfAGuideWhosePointsShowGoesFromItsBottomToItsTopAlongItsLine()
    {
        Guid guide = Guide(2, 0, 2, 10);
        Rhino.Geometry.Point3d[]? corners = OnRhino.Get(() => CurvaLite.Display.Handles.Drawing.Plane(CurvaLite.Models.Find(Doc)!, guide));
        Assert.That(corners, Is.Not.Null);
        Assert.That(corners!.Select(c => (c.X, c.Y)), Is.EqualTo(new[] { (2.0, 0.0), (2.0, 10.0), (2.0, 10.0), (2.0, 0.0) }).Within(1e-6));
        Assert.That(corners![2].Z, Is.GreaterThan(corners[0].Z));
        Assert.That((corners[0].Z, corners[1].Z, corners[2].Z, corners[3].Z), Is.EqualTo((corners[0].Z, corners[0].Z, corners[2].Z, corners[2].Z)));
    }

    [Test]
    public void WithoutCurvaLiteAGuideIsAnOrdinaryBlock()
    {
        string file = System.IO.Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, "plain-guide.3dm");
        Guid guide = Guide(0, 0, 0, 10);
        Type($"_-Save {file} _Enter");
        using Rhino.FileIO.File3dm plain = Rhino.FileIO.File3dm.Read(file);
        Rhino.Geometry.InstanceReferenceGeometry block = (Rhino.Geometry.InstanceReferenceGeometry)plain.Objects.FindId(guide).Geometry;
        Rhino.FileIO.File3dmObject[] parts = [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(i => plain.Objects.FindId(i))];
        Assert.That(parts, Is.Not.Empty);
    }

    [Test]
    public void AGridHasItsRowsAndColumns()
    {
        OnRhino.Do(GuideGridCommand.Instance.ResetOptions);
        OneAction(() => Type("_-GuideGrid _Rows=2 _Columns=3 0,0 10,8"));
        Guid[] grid = Ids(ObjectKind.Guide);
        Assert.That(grid.Select(GuideLabelOf), Is.EquivalentTo(new[] { "A", "B", "C", "1", "2" }));
    }

    [Test]
    public void AGridCanTakeAnotherStyleForAllItsGuides()
    {
        GuideStyle start = OnRhino.Get(() => (GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).Single());
        Edit(Edits.AddStyle(start with { Name = "Gridlines" }, ObjectKind.Guide));
        OneAction(() => Type("_-GuideGrid _Rows=2 _Columns=2 _Style=Gridlines 0,0 10,8"));
        Assert.That(Ids(ObjectKind.Guide).Select(id => Setting(id, "style")!.GetValue<string>()), Is.All.EqualTo("Gridlines"));
    }

    [Test]
    public void MovingAGuideMovesWhatLiesOnItAndStretchesWhatEndsOnIt()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid along = Wall(0, 0, 0, 6);
        Guid ending = Wall(0, 3, 4, 3);
        Guid column = Column(0, 6);
        Guid box = AddBox(-0.5, -0.5, 0, 0, 0.5, 1);
        Guid elsewhere = Column(3, 0);
        Point3d ends = Middle(ending);
        OneAction(() => MoveWithRhino([guide], 2));
        Assert.That(Middle(along).X, Is.EqualTo(2).Within(1e-6), "the wall along it moved");
        Assert.That(Middle(column).X, Is.EqualTo(2).Within(1e-6), "the column on it moved");
        Assert.That(Box(box).Max.X, Is.EqualTo(2).Within(1e-6), "the box with an edge on it moved");
        Assert.That(Middle(elsewhere).X, Is.EqualTo(3).Within(1e-6), "what is elsewhere stays");
        Assert.That(Box(ending).Max.X, Is.EqualTo(4).Within(0.2), "the far end of the wall that ends on it stays");
        Assert.That(Middle(ending).X, Is.GreaterThan(ends.X + 0.5), "and its near end went along");
    }

    [Test]
    public void WhatWasLetGoStays()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid wall = Wall(0, 0, 0, 6);
        Guid box = AddBox(-0.5, -0.5, 0, 0, 0.5, 1);
        OnRhino.Do(() => GuideMoves.SetFree(Doc, [wall, box], true));
        MoveWithRhino([guide], 2);
        Assert.That(Middle(wall).X, Is.EqualTo(0).Within(1e-6));
        Assert.That(Box(box).Max.X, Is.EqualTo(0).Within(1e-6));
        OnRhino.Do(() => GuideMoves.SetFree(Doc, [wall], false));
        MoveWithRhino([guide], -2);
        Assert.That(Middle(wall).X, Is.EqualTo(0).Within(1e-6), "it is not on the guide any more");
    }

    [Test]
    public void ObjectsMovedTogetherWithTheGuideMoveOnce()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid wall = Wall(0, 0, 0, 6);
        Guid box = AddBox(-0.5, -0.5, 0, 0, 0.5, 1);
        MoveWithRhino([guide, wall, box], 2);
        Assert.That(Middle(wall).X, Is.EqualTo(2).Within(1e-6));
        Assert.That(Box(box).Max.X, Is.EqualTo(2).Within(1e-6));
    }

    [Test]
    public void ACopyOrADraggedEndMovesNothing()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid wall = Wall(0, 0, 0, 6);
        Select(guide);
        Type("_Copy 0,0,0 3,0,0 _Enter");
        Select();
        Guid copy = Ids(ObjectKind.Guide).Single(id => id != guide);
        Assert.That(GuideLabelOf(copy), Is.EqualTo("G2"));
        Assert.That(Middle(wall).X, Is.EqualTo(0).Within(1e-6));
        Handle end = OnRhino.Get(() => Handle.Of(Known(guide), Models.For(Doc).Units)).Single(h => h.Kind == HandleKind.GuideEnd);
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Drag", end.Edit([0, 9, 0], Doc)));
        Assert.That(Box(guide).Max.Y, Is.GreaterThan(9));
        Assert.That(Middle(wall).Y, Is.EqualTo(3).Within(1e-6));
    }

    [Test]
    public void ArrowsChangeHowFarUpAndDownItReaches()
    {
        Guid guide = Guide(0, 0, 0, 6);
        Handle[] handles = OnRhino.Get(() => Handle.Of(Known(guide), Models.For(Doc).Units));
        Assert.That(handles.Select(h => h.Kind), Is.EquivalentTo(new[] { HandleKind.GuideStart, HandleKind.GuideEnd, HandleKind.GuideTop, HandleKind.GuideBottom }));
        Assert.That(handles.Single(h => h.Kind == HandleKind.GuideTop).Place.Z, Is.EqualTo(4).Within(1e-9), "4 m above the only level");
        OnRhino.Do(() => Assert.That(handles.Single(h => h.Kind == HandleKind.GuideTop).OnScreen(View("Top").ActiveViewport), Is.Null, "not from above"));
        Handle top = handles.Single(h => h.Kind == HandleKind.GuideTop);
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Drag", top.Edit([0, 0, 7], Doc)));
        Assert.That(Setting(guide, "top")!.GetValue<double>(), Is.EqualTo(7).Within(1e-9));
    }

    [Test]
    public void FromAsideOnlyAGuideThatRunsAwayShows()
    {
        Guid away = Guide(0, 0, 0, 6);
        Guid across = Guide(-1, 2, 5, 2);
        DrawnGuide[] seen = SeenFromAside(0, 1);
        Assert.That(seen.Select(g => g.Id), Is.EqualTo(new[] { away }));
        Assert.That(seen[0].Labels, Is.Not.Empty);
        Show("Front", new(-2, 0, -1, 6, 0, 5));
        OnRhino.Do(() =>
        {
            Assert.That(SectionViews.Hides(Doc.Objects.FindId(away), View("Front").ActiveViewport), "drawn upright instead");
            Assert.That(SectionViews.Hides(Doc.Objects.FindId(across), View("Top").ActiveViewport), Is.False);
        });
    }

    [Test]
    public void AStyleCanHideItsGuidesOrHoldOnlySomeKinds()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid wall = Wall(0, 0, 0, 6);
        Guid column = Column(0, 7);
        GuideStyle start = OnRhino.Get(() => (GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).Single());
        Edit(Edits.AddStyle(start with { Name = "Walls only", Shows = "nowhere", Holds = start.Holds with { Columns = false } }, ObjectKind.Guide));
        PanelTests.Change(ObjectKind.Guide, [guide], "style", "Walls only");
        OnRhino.Do(() => Assert.That(SectionViews.Hides(Doc.Objects.FindId(guide), View("Top").ActiveViewport)));
        MoveWithRhino([guide], 1);
        Assert.That(Middle(wall).X, Is.EqualTo(1).Within(1e-6));
        Assert.That(Middle(column).X, Is.EqualTo(0).Within(1e-6));
    }

    [Test]
    public void AGuideGetsNoTagAsItHasALabel()
    {
        Guid guide = Guide(0, 0, 0, 6);
        Select();
        Type($"_-Tag _SelID {guide} _Enter");
        Assert.That(Ids(ObjectKind.Tag), Is.Empty);
    }

    [Test]
    public void ThePanelChangesTheLabel()
    {
        Guid guide = Guide(0, 0, 0, 6);
        PanelTests.Change(ObjectKind.Guide, [guide], "name", "G7");
        Assert.That(GuideLabelOf(guide), Is.EqualTo("G7"));
        AssertRight();
    }

    [Test]
    public void APlanDrawingShowsTheGuides()
    {
        Wall(0, 0, 0, 6);
        Guide(0, -1, 0, 7);
        Guid plan = Plan(-2, -3, 3, 9, 20, 0);
        Assert.That(Parts(plan, CurvaLite.Drawings.PartKind.GuideLine), Is.Not.Empty);
        Assert.That(Parts(plan, CurvaLite.Drawings.PartKind.GuideLabel), Is.Not.Empty);
    }

    [Test]
    public void InAnotherUnitAGuideKeepsItsSize()
    {
        NewModel(Rhino.UnitSystem.Millimeters);
        Guid guide = Guide(0, 0, 0, 6000);
        Guid wall = Wall(0, 0, 0, 3000);
        Assert.That(Box(guide).Max.Y, Is.GreaterThan(6200).And.LessThan(7000));
        MoveWithRhino([guide], 1000);
        Assert.That(Middle(wall).X, Is.EqualTo(1000).Within(1e-3));
    }
}
