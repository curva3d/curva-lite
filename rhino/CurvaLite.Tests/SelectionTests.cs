using NUnit.Framework;
using CurvaLite.Drawings;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The select commands and Update: what is chosen, how many are said, and what is left out.</summary>
public sealed class SelectionTests : SlabsTest
{
    private static bool IsSelected(Guid id) => OnRhino.Get(() => Doc.Objects.FindId(id).IsSelected(false) > 0);

    [Test]
    public void AKindCommandSelectsEveryObjectOfItsKindAndSaysHowMany()
    {
        Guid first = Wall(0, 0, 4, 0);
        Guid second = Wall(0, 1, 4, 1);
        Guid opening = Opening(1, 0);
        Type("_-SelWalls _Enter");
        Assert.That(History, Does.Contain("2 walls selected."));
        Assert.That(IsSelected(first), Is.True);
        Assert.That(IsSelected(second), Is.True);
        Assert.That(IsSelected(opening), Is.False);
    }

    [Test]
    public void HiddenAndLockedObjectsAreLeftOut()
    {
        Guid hidden = Wall(0, 0, 4, 0);
        Guid locked = Wall(0, 1, 4, 1);
        Guid shown = Wall(0, 2, 4, 2);
        OnRhino.Do(() => Doc.Objects.Hide(hidden, true));
        OnRhino.Do(() => Doc.Objects.Lock(locked, true));
        Type("_-SelWalls _Enter");
        Assert.That(History, Does.Contain("1 wall selected."));
        Assert.That(IsSelected(hidden), Is.False);
        Assert.That(IsSelected(locked), Is.False);
        Assert.That(IsSelected(shown), Is.True);
    }

    [Test]
    public void ACommandSaysWhenThereIsNothingToSelect()
    {
        Wall(0, 0, 4, 0);
        Type("_-SelSlabs");
        Assert.That(History, Does.Contain("There are no slabs to select."));
    }

    [Test]
    public void SelCurvaLiteSelectsEveryObjectOfCurvaLite()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(1, 0);
        Type("_-SelCurvaLite");
        Assert.That(History, Does.Contain("2 objects selected."));
        Assert.That(IsSelected(wall), Is.True);
        Assert.That(IsSelected(opening), Is.True);
    }

    [Test]
    public void SameKindUsesTheSelectedObject()
    {
        Guid first = Wall(0, 0, 4, 0);
        Guid second = Wall(0, 1, 4, 1);
        Guid opening = Opening(1, 0);
        Select(first);
        Type("_-SelSameKind");
        Assert.That(History, Does.Contain("2 objects selected."));
        Assert.That(IsSelected(second), Is.True);
        Assert.That(IsSelected(opening), Is.False);
    }

    [Test]
    public void ASelectCommandAddsToWhatIsSelectedAndKeepsThePickedObject()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid opening = Opening(1, 0);
        Select(opening);
        Type("_-SelWalls _Enter");
        Assert.That(IsSelected(wall), Is.True);
        Assert.That(IsSelected(opening), Is.True, "what was selected stays");
    }

    [Test]
    public void SameKindWithNothingSelectedAsksForObjectsUntilEnter()
    {
        Guid first = Wall(0, 0, 4, 0);
        Guid second = Wall(0, 1, 4, 1);
        Guid opening = Opening(1, 0);
        Type($"_-SelSameKind _SelID {first} _Enter");
        Assert.That(IsSelected(first), Is.True, "the picked object stays selected");
        Assert.That(IsSelected(second), Is.True);
        Assert.That(IsSelected(opening), Is.False);
    }

    [Test]
    public void SameStyleLeavesOutAnotherStyle()
    {
        Guid plain = Wall(0, 0, 4, 0);
        Guid other = Make("_-Wall _Style Outside_wall_350_mm 0,2 4,2 _Enter _Enter", ObjectKind.Wall);
        Select(plain);
        Type("_-SelSameStyle");
        Assert.That(History, Does.Contain("1 object selected."));
        Assert.That(IsSelected(other), Is.False);
    }

    [Test]
    public void SameStyleSelectsTheSlabsOfThatStyleOnly()
    {
        Guid first = Slab(0, 0, 4, 4);
        Guid same = Slab(6, 0, 10, 4);
        Guid other = Slab(12, 0, 16, 4, "_Style=Concrete_200_mm");
        Select(first);
        Type("_-SelSameStyle");
        Assert.That(IsSelected(same), Is.True);
        Assert.That(IsSelected(other), Is.False);
    }

    [Test]
    public void UpdateWithOnlyAWallSelectedSaysThereIsNothingToUpdate()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Select(wall);
        Type("_-Update");
        Assert.That(History, Does.Contain("Nothing in the selection needs updating."));
    }

    [Test]
    public void ConnectedWallsSelectsTheWallsThatJoinThePickedOne()
    {
        Guid first = Wall(0, 0, 4, 0);
        Guid joined = Wall(4, 0, 4, 4);
        Guid apart = Wall(0, 6, 4, 6);
        Select(first);
        Type("_-SelWalls ConnectedWalls");
        Assert.That(History, Does.Contain("2 walls selected."));
        Assert.That(IsSelected(joined), Is.True);
        Assert.That(IsSelected(apart), Is.False);
    }

    [Test]
    public void ContainedDoorsSelectsTheDoorsInThePickedWall()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Guid otherWall = Wall(0, 3, 4, 3);
        Select(wall);
        Type("_-SelWalls ContainedDoors");
        Assert.That(History, Does.Contain("1 door selected."));
        Assert.That(IsSelected(door), Is.True);
        Assert.That(IsSelected(otherWall), Is.False);
    }

    [Test]
    public void ASlabIsSelectedAsOneSlab()
    {
        Guid slab = Slab(0, 0, 4, 4);
        Wall(0, 6, 4, 6);
        Type("_-SelSlabs");
        Assert.That(History, Does.Contain("1 slab selected."));
        Assert.That(IsSelected(slab), Is.True);
    }

    [Test]
    public void ObjectsInsideABlockAreNotSelected()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OnRhino.Do(() =>
        {
            // A block of the wall's own geometry, with its attributes, so that the wall lies inside a block.
            InstanceObject block = (InstanceObject)Doc.Objects.FindId(wall);
            RhinoObject[] inner = block.InstanceDefinition.GetObjects();
            Doc.InstanceDefinitions.Add("HoldingWall", "", Point3d.Origin,
                inner.Select(o => o.Geometry).ToArray(), inner.Select(o => o.Attributes).ToArray());
            Doc.Objects.Delete(wall, true);
            Doc.Objects.AddInstanceObject(Doc.InstanceDefinitions.Find("HoldingWall").Index, Transform.Identity);
        });
        Type("_-SelWalls _Enter");
        Assert.That(History, Does.Contain("There are no walls to select."), History);
    }
    /// <summary>Selects the one object of the kind and leaves another object of the model unselected.</summary>
    private void AssertOnlyThisIsSelected(string command, string count, Guid wanted, Guid other)
    {
        Type(command);
        Assert.That(History, Does.Contain(count), History);
        Assert.That(IsSelected(wanted), Is.True, command);
        Assert.That(IsSelected(other), Is.False, command);
    }

    [Test]
    public void SelWindowsSelectsOnlyWindows()
    {
        Wall(0, 0, 4, 0);
        Guid window = Make("_-Window 2,0 2,1 _Enter", ObjectKind.Window);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelWindows", "1 window selected.", window, other);
    }

    [Test]
    public void SelColumnsSelectsOnlyColumns()
    {
        Guid column = Make("_-Column 2,2 _Enter _Enter", ObjectKind.Column);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelColumns", "1 column selected.", column, other);
    }

    [Test]
    public void SelBeamsSelectsOnlyBeams()
    {
        Guid beam = Make("_-Beam 0,0,3 4,0,3 _Enter", ObjectKind.Beam);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelBeams", "1 beam selected.", beam, other);
    }

    [Test]
    public void SelStairsSelectsOnlyStairs()
    {
        Guid stair = Make("_-Stair 30,0 35,0 _Enter _Enter", ObjectKind.Stair);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelStairs", "1 stair selected.", stair, other);
    }

    [Test]
    public void SelRailingsSelectsOnlyRailings()
    {
        Guid railing = Make("_-Railing 40,0 44,0 _Enter _Enter", ObjectKind.Railing);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelRailings", "1 railing selected.", railing, other);
    }

    [Test]
    public void SelCurtainWallsSelectsOnlyCurtainWalls()
    {
        Guid curtain = Make("_-CurtainWall 50,0 54,0 _Enter _Enter", ObjectKind.CurtainWall);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelCurtainWalls", "1 curtain wall selected.", curtain, other);
    }

    [Test]
    public void SelSpacesSelectsOnlySpaces()
    {
        Wall(0, 0, 6, 0);
        Wall(6, 0, 6, 4);
        Wall(6, 4, 0, 4);
        Wall(0, 4, 0, 0);
        Guid space = Make("_-Space _Style=Room 2,2 _Enter _Enter", ObjectKind.Space);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelSpaces", "1 space selected.", space, other);
    }

    [Test]
    public void SelTagsSelectsOnlyTags()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid tag = Make($"_-Tag _SelID {wall} _Enter", ObjectKind.Tag);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelTags", "1 tag selected.", tag, other);
    }

    [Test]
    public void SelGuidesSelectsOnlyGuides()
    {
        Guid guide = Make("_-Guide 0,0 0,10 _Enter", ObjectKind.Guide);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelGuides", "1 guide selected.", guide, other);
    }

    [Test]
    public void SelSectionLinesSelectsOnlySectionLines()
    {
        Guid line = Make("_-SectionLine 0,0 4,0 _Enter 2,3 _Enter", ObjectKind.Section);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelSectionLines", "1 section line selected.", line, other);
    }

    [Test]
    public void SelPlanDrawingsSelectsOnlyPlanDrawings()
    {
        Wall(0, 0, 4, 0);
        Guid plan = Plan(0, 0, 4, 4, 12, 0);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelPlanDrawings", "1 plan drawing selected.", plan, other);
    }

    [Test]
    public void SelSectionDrawingsSelectsOnlySectionDrawings()
    {
        Wall(0, 0, 4, 0);
        Guid line = Make("_-SectionLine 0,0 4,0 _Enter 2,3 _Enter", ObjectKind.Section);
        Select(line);
        Guid section = Draw("_-SectionDrawing 12,0");
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelSectionDrawings", "1 section drawing selected.", section, other);
    }

    [Test]
    public void ScriptWithoutAnOptionSelectsAllWalls()
    {
        Guid first = Wall(0, 0, 4, 0);
        Guid second = Wall(0, 6, 4, 6);
        Type("_-SelWalls _Enter");
        Assert.That(History, Does.Contain("2 walls selected."));
        Assert.That(IsSelected(first), Is.True);
        Assert.That(IsSelected(second), Is.True);
    }

    [Test]
    public void ScriptContainedWindowsSelectsTheWindowsInThePickedWall()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid window = Make("_-Window 2,0 2,1 _Enter", ObjectKind.Window);
        Guid other = Wall(0, 8, 4, 8);
        Select(wall);
        Type("_-SelWalls ContainedWindows");
        Assert.That(History, Does.Contain("1 window selected."), History);
        Assert.That(IsSelected(window), Is.True);
        Assert.That(IsSelected(other), Is.False);
    }

    [Test]
    public void JoinedWallsWithinOneMillimetreInMetresAreSelected()
    {
        Guid first = Wall(0, 0, 4, 0);
        Guid joined = Wall(4.0005, 0, 4.0005, 4);
        Guid apart = Wall(4.002, 0, 4.002, 4);
        Select(first);
        Type("_-SelWalls ConnectedWalls");
        Assert.That(IsSelected(joined), Is.True, "0.5 mm apart should join");
        Assert.That(IsSelected(apart), Is.False, "2 mm apart should not join");
    }

    [Test]
    public void JoinedWallsWithinOneMillimetreInFeetAreSelected()
    {
        NewModel(UnitSystem.Feet);
        double halfMm = 0.0005 / 0.3048, twoMm = 0.002 / 0.3048;
        Guid first = Wall(0, 0, 4, 0);
        Guid joined = Wall(4 + halfMm, 0, 4 + halfMm, 4);
        Guid apart = Wall(4 + twoMm, 0, 4 + twoMm, 4);
        Select(first);
        Type("_-SelWalls ConnectedWalls");
        Assert.That(IsSelected(joined), Is.True, "0.5 mm apart should join");
        Assert.That(IsSelected(apart), Is.False, "2 mm apart should not join");
    }
    [Test]
    public void SelTablesSelectsOnlyTables()
    {
        Guid other = Wall(0, 8, 4, 8);
        Type("_-Table 20,0,0");
        Guid table = OnRhino.Get(() => PlacedTable.All(Doc).Single().Block.Id);
        AssertOnlyThisIsSelected("_-SelTables", "1 table selected.", table, other);
    }

    [Test]
    public void SelDoorsSelectsOnlyDoors()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Guid other = Wall(0, 8, 4, 8);
        AssertOnlyThisIsSelected("_-SelDoors", "1 door selected.", door, other);
    }

    [Test]
    public void SelOpeningsSelectsOnlyOpenings()
    {
        Wall(0, 0, 4, 0);
        Guid opening = Opening(1, 0);
        Guid window = Make("_-Window 3,0 3,1 _Enter", ObjectKind.Window);
        AssertOnlyThisIsSelected("_-SelOpenings", "1 opening selected.", opening, window);
    }

    [Test]
    public void SameStyleSelectsTheOpeningsOfThatStyleOnly()
    {
        Wall(0, 0, 4, 0);
        Guid first = Opening(1, 0);
        Guid same = Opening(2, 0);
        Guid window = Make("_-Window 3,0 3,1 _Enter", ObjectKind.Window);
        Select(first);
        Type("_-SelSameStyle");
        Assert.That(IsSelected(same), Is.True);
        Assert.That(IsSelected(window), Is.False);
    }

    [Test]
    public void SelOpeningElevationsSelectsOnlyOpeningElevations()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Guid other = Wall(0, 8, 4, 8);
        Select(door);
        Guid[] before = Drawings();
        Type("_OpeningElevation 20,0,0 30,0,0");
        Guid elevation = Drawings().Except(before).Single();
        AssertOnlyThisIsSelected("_-SelOpeningElevations", "1 opening elevation selected.", elevation, other);
    }
}

/// <summary>Update: one undo step, which changes the spaces that the walls close.</summary>
public sealed class UpdateTests : SpacesTest
{
    [Test]
    public void UpdateIsOneUndoStep()
    {
        Wall(0, 0, 6, 0);
        Wall(6, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        Wall(6, 4, 0, 4);
        Wall(0, 4, 0, 0);
        OneAction(() => Type("_-Update"));
        Assert.That(Area(space), Is.GreaterThan(0));
    }
}
