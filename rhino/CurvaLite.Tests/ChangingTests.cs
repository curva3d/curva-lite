using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Every row of the table “Changing them afterwards” in docs/behaviour/01-first-wall-and-door.md.</summary>
public sealed class ChangingTests : RhinoTest
{
    private void Drag(Guid id, string point, string to)
    {
        Select(id);
        Type($"_MoveObjectPoint _{point} {to}");
    }

    private static double Along(Guid door) =>
        OnRhino.Get(() => Models.Find(Doc)!.Get(door)!.DoorHandles!.Point[0]);

    [Test]
    public void SelectingAWallOrDoorShowsItsControlPoints()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Select(wall);
        Assert.That(OnRhino.Get(() => Display.Handles.Shown(Doc).Length), Is.EqualTo(6));
        Select(door);
        Assert.That(OnRhino.Get(() => Display.Handles.Shown(Doc).Length), Is.EqualTo(4));
        Select();
        Assert.That(OnRhino.Get(() => Display.Handles.Shown(Doc).Length), Is.Zero);
    }

    [Test]
    public void DraggingAnEndPointStretchesAndTurnsAndUpdatesCornersAndDoors()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid other = Wall(4, 0, 4, 3);
        Guid door = Door(1, 0);
        Assert.That(Box(other).Min.Y, Is.EqualTo(-0.15).Within(1e-5), "the corner");
        OneAction(() => Drag(wall, "EndPoint", "3,3"));
        Assert.That(Box(other).Min.Y, Is.EqualTo(0).Within(1e-5), "no corner any more");
        Assert.That(Host(door), Is.EqualTo(wall));
        OneAction(() => Drag(wall, "StartPoint", "-1,3"));
        AssertVolume(wall, FourMetreWall - DoorOpening);
    }

    [Test]
    public void DraggingASideArrowStretchesWithoutTurning()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(1, 0);
        OneAction(() => Drag(wall, "EndArrow", "6,2"));
        AssertBox(wall, new Point3d(0, -0.15, 0), new Point3d(6, 0.15, 2.7));
        OneAction(() => Drag(wall, "StartArrow", "-1,2"));
        AssertBox(wall, new Point3d(-1, -0.15, 0), new Point3d(6, 0.15, 2.7));
        AssertVolume(wall, (7 * 0.3 * 2.7) - DoorOpening);
    }

    [Test]
    public void NoUpAndDownArrowShowsInAViewFromAbove()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Select(wall);
        string[] Arrows(string view) => OnRhino.Get(() => CurvaLite.Display.Handles.Shown(Doc, Doc.Views.First(v => v.ActiveViewport.Name == view).ActiveViewport).Select(h => h.Kind.ToString()).ToArray());
        Assert.That(Arrows("Perspective"), Does.Contain("TopArrow").And.Contain("BottomArrow"));
        Assert.That(Arrows("Top"), Does.Contain("StartPoint").And.Not.Contain("TopArrow").And.Not.Contain("BottomArrow"));
        Assert.That(Arrows("Front"), Does.Contain("TopArrow"));
    }

    [Test]
    public void DraggingTheTopArrowChangesTheHeight()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OneAction(() => Drag(wall, "TopArrow", "2,0,3.5"));
        AssertBox(wall, new Point3d(0, -0.15, 0), new Point3d(4, 0.15, 3.5));
    }

    [Test]
    public void DraggingTheBottomArrowMovesTheWallUp()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        OneAction(() => Drag(wall, "BottomArrow", "2,0,1"));
        AssertBox(wall, new Point3d(0, -0.15, 1), new Point3d(4, 0.15, 3.7));
        AssertVolume(wall, FourMetreWall - DoorOpening);
        Assert.That(Box(door).Min.Z, Is.EqualTo(1).Within(0.01));
    }

    [Test]
    public void DraggingADoorSlidesItOrPutsItInAnotherWall()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid other = Wall(0, 5, 4, 5);
        Guid door = Door(1, 0);
        OneAction(() => Drag(door, "BaseCentre", "3,0.2"));
        Assert.That(Along(door), Is.EqualTo(3).Within(1e-9));
        AssertVolume(wall, FourMetreWall - DoorOpening);
        OneAction(() => Drag(door, "BaseCentre", "2,5.1"));
        Assert.That(Host(door), Is.EqualTo(other));
        AssertVolume(wall, FourMetreWall);
        AssertVolume(other, FourMetreWall - DoorOpening);
    }

    [TestCase("0,0.29", true, TestName = "MovingADoorLessThanAWallThicknessSnapsBack")]
    [TestCase("0,0.31", false, TestName = "MovingADoorFurtherMakesItFree")]
    [TestCase("2.2,0", true, TestName = "MovingADoorPartlyPastTheEndKeepsIt")]
    [TestCase("2.4,0", false, TestName = "MovingADoorPastTheEndMakesItFree")]
    public void MovingADoor(string by, bool staysIn)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Select(door);
        string before = State();
        void Move() => Type($"_Move 0,0 {by}");
        if (by == "0,0.29")
        {
            // It snaps back to where it was, so there is nothing left to undo.
            Move();
            Assert.That(State(), Is.EqualTo(before));
        }
        else
        {
            OneAction(Move);
        }
        Assert.That(Host(door), Is.EqualTo(staysIn ? wall : null));
        AssertRight();
        double left = by switch { "0,0.29" => DoorOpening, "2.2,0" => 0.15 * 2 * 0.3, _ => 0 };
        AssertVolume(wall, FourMetreWall - left);
    }

    [Test]
    public void RaisingADoorRaisesItsOpening()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Select(door);
        OneAction(() => Type("_Move 0,0,0 0,0,1"));
        Assert.That(Host(door), Is.EqualTo(wall));
        AssertVolume(wall, FourMetreWall - (0.7 * 1.7 * 0.3));
        OneAction(() => Type("_Move 0,0,0 0,0,2"));
        Assert.That(Host(door), Is.EqualTo(wall));
        AssertVolume(wall, FourMetreWall);
    }

    [Test]
    public void RotatingADoorInAWallTurnsItBack()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Select(door);
        string before = State();
        Type("_Rotate 2,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(Host(door), Is.EqualTo(wall));
    }

    [Test]
    public void CopyingADoorAlongItsWallCutsAnotherOpening()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Select(door);
        OneAction(() => Type("_Copy 0,0 2,0 _Enter"));
        Assert.That(Ids(ObjectKind.Door).Select(Host), Is.All.EqualTo(wall));
        AssertVolume(wall, FourMetreWall - (2 * DoorOpening));
        // Doors may overlap.
        Select(door);
        OneAction(() => Type("_Copy 0,0 0.35,0 _Enter"));
        AssertVolume(wall, FourMetreWall - (2.5 * DoorOpening));
    }

    [Test]
    public void SeveralCopiesAtOnceAreOneAction()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Select(wall, door);
        OneAction(() => Type("_Copy 0,0 0,2 0,4 _Enter"));
        Assert.That(Ids(ObjectKind.Wall).Select(Volume), Is.All.EqualTo(FourMetreWall - DoorOpening).Within(1e-5));
        Assert.That(Ids(ObjectKind.Door).Select(Host), Is.Unique);
    }

    [Test]
    public void BringingAFreeDoorToAWallPutsItIn()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Make($"_-Door {DoorSize} 2,3 5,3 2,5 _Enter", ObjectKind.Door);
        OneAction(() => Drag(door, "BaseCentre", "2,0.1"));
        Assert.That(Host(door), Is.EqualTo(wall));
        AssertVolume(wall, FourMetreWall - DoorOpening);
        Guid second = Make($"_-Door {DoorSize} 1,3 5,3 1,5 _Enter", ObjectKind.Door);
        Select(second);
        OneAction(() => Type("_Move 1,3 1,0.1"));
        AssertVolume(wall, FourMetreWall - (2 * DoorOpening));
    }

    [Test]
    public void DraggingTheOpeningSideAcrossTheWallTurnsTheDoorRound()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        OneAction(() => Drag(door, "OpeningSide", "2,-1"));
        Assert.That(Setting(door, "opens_to")!.GetValue<string>(), Is.EqualTo("right"));
    }

    [TestCase("_Move 0,0 10,3", TestName = "MovingAWallWithItsDoors")]
    [TestCase("_Copy 0,0 10,3 _Enter", TestName = "CopyingAWallWithItsDoors")]
    [TestCase("_Rotate 0,0 37", TestName = "RotatingAWallWithItsDoors")]
    [TestCase("_Mirror 0,5 7,6", TestName = "MirroringAWallWithItsDoors")]
    public void ChangingWallsAndDoorsTogetherKeepsEverything(string command)
    {
        Guid[] walls = [Wall(0, 0, 4, 0), Wall(4, 0, 4, 3)];
        Guid[] doors = [Door(1, 0), Make($"_-Door {DoorSize} 4,1.5 2,1.5 _Enter", ObjectKind.Door)];
        double[] before = [.. walls.Select(Volume)];
        Select([.. walls, .. doors]);
        OneAction(() => Type(command));
        Guid[] all = Ids(ObjectKind.Wall);
        int copies = all.Length / 2;
        Assert.That(all.Select(Volume).Order(), Is.EqualTo(Enumerable.Repeat(before, copies).SelectMany(v => v).Order()).Within(1e-5));
        Assert.That(Ids(ObjectKind.Door).Select(Host).Distinct().Count(), Is.EqualTo(2 * copies));
    }

    [TestCase("_Move 0,0 0,3", TestName = "MovingOnlyAWall")]
    [TestCase("_Move 0,0,0 0,0,3", TestName = "RaisingOnlyAWall")]
    [TestCase("_Rotate 0,0 90", TestName = "RotatingOnlyAWall")]
    public void ChangingOnlyAWallTakesItsDoorsAlong(string command)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        // A door is 50% open at first, which puts the middle of its box outside the wall; this one is shut.
        PanelTests.Change(ObjectKind.Door, [door], "aperture", "0");
        Select(wall);
        OneAction(() => Type(command));
        AssertVolume(wall, FourMetreWall - DoorOpening);
        Assert.That(Host(door), Is.EqualTo(wall));
        Point3d middle = Box(door).Center;
        BoundingBox wallBox = Box(wall);
        Assert.That(wallBox.Contains(middle), Is.True);
    }

    [Test]
    public void CopyingOnlyAWallCopiesNoDoors()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(1, 0);
        Select(wall);
        OneAction(() => Type("_Copy 0,0 0,3 _Enter"));
        Assert.That(Ids(ObjectKind.Door), Has.Length.EqualTo(1));
        AssertVolume(Ids(ObjectKind.Wall).Single(id => id != wall), FourMetreWall);
    }

    [Test]
    public void DeletingADoorClosesItsOpening()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Select(door);
        OneAction(() => Type("_Delete"));
        Assert.That(Exists(door), Is.False);
        AssertVolume(wall, FourMetreWall);
    }

    [Test]
    public void DeletingAWallDeletesItsDoorsAndOpensItsCorners()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid other = Wall(4, 0, 4, 3);
        Guid door = Door(1, 0);
        Select(wall);
        OneAction(() => Type("_Delete"));
        Assert.That((Exists(wall), Exists(door)), Is.EqualTo((false, false)));
        AssertVolume(other, 3 * 0.3 * 2.7);
    }

    [Test]
    public void ScalingAWallKeepsItsThicknessAndItsDoorSize()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Select(wall);
        OneAction(() => Type("_Scale 0,0 2"));
        AssertBox(wall, new Point3d(0, -0.15, 0), new Point3d(8, 0.15, 5.4));
        AssertVolume(wall, (8 * 0.3 * 5.4) - DoorOpening);
        Assert.That(Along(door), Is.EqualTo(2).Within(1e-9));
    }

    [Test]
    public void ScalingADoorChangesItsWidthAndHeight()
    {
        Wall(0, 0, 4, 4);
        Guid door = Make($"_-Door {DoorSize} 2,2 0,4 _Enter", ObjectKind.Door);
        Select(door);
        OneAction(() => Type("_Scale 2,2 1.2"));
        Assert.That(Setting(door, "width")!.GetValue<double>(), Is.EqualTo(0.84).Within(1e-9));
        Assert.That(Setting(door, "height")!.GetValue<double>(), Is.EqualTo(2.4).Within(1e-9));
    }

    [Test]
    public void ScalingADoorInOneDirectionChangesOnlyThat()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Select(door);
        OneAction(() => Type("_Scale1D 2,0 3,0 4,0"));
        Assert.That(Setting(door, "width")!.GetValue<double>(), Is.EqualTo(1.4).Within(1e-9));
        Assert.That(Setting(door, "height")!.GetValue<double>(), Is.EqualTo(2).Within(1e-9));
        AssertVolume(wall, FourMetreWall - (2 * DoorOpening));
    }

    [Test]
    public void ScalingADoorFurtherThanItsStyleAllowsIsPutBack()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        string before = State();
        Select(door);
        Type("_Scale 2,0 3");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("must be between"));
    }

    [Test]
    public void BendChangesNothing()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        string before = State();
        Select(wall, door);
        Type("_Bend 0,0 4,0 4,2");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void TiltingIsPutBack()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(2, 0);
        string before = State();
        Select(wall);
        Type("_Rotate3D 0,0,0 1,0,0 45");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("stay upright"));
    }

    [Test]
    public void ExplodingMakesOrdinarySolids()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Select(door);
        OneAction(() => Type("_Explode"));
        Assert.That(Ids(ObjectKind.Door), Is.Empty);
        AssertVolume(wall, FourMetreWall);
        Select(wall);
        OneAction(() => Type("_Explode"));
        Assert.That(Ids(ObjectKind.Wall), Is.Empty);
        double solids = OnRhino.Get(() => Doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.Brep)
            .Select(o => (Brep)o.Geometry).Where(b => b.IsSolid).Max(b => b.GetVolume()));
        Assert.That(solids, Is.EqualTo(FourMetreWall).Within(1e-5));
    }

    [Test]
    public void ExplodingAWallDeletesItsDoorsAndKeepsItsOpenings()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Guid other = Wall(0, 5, 4, 5);
        Guid otherDoor = Door(2, 5);
        Select(wall);
        OneAction(() => Type("_Explode"));
        Assert.That((Exists(wall), Exists(door)), Is.EqualTo((false, false)));
        Assert.That((Exists(other), Exists(otherDoor)), Is.EqualTo((true, true)));
        Assert.That(LooseSolids(), Is.EqualTo(new[] { FourMetreWall - DoorOpening }).Within(1e-5));
    }

    [Test]
    public void ExplodingADoorLeavesItsSolidsAndClosesTheOpening()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        double solids = Volume(door);
        Select(door);
        OneAction(() => Type("_Explode"));
        Assert.That(Exists(door), Is.False);
        AssertVolume(wall, FourMetreWall);
        Assert.That(LooseSolids().Sum(), Is.EqualTo(solids).Within(1e-5));
    }

    [Test]
    public void ExplodingAWallWithItsDoorLeavesTheSolidsOfBoth()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        double solids = Volume(wall) + Volume(door);
        Select(wall, door);
        OneAction(() => Type("_Explode"));
        Assert.That((Exists(wall), Exists(door)), Is.EqualTo((false, false)));
        Assert.That(LooseSolids().Sum(), Is.EqualTo(solids).Within(1e-5));
    }

    /// <summary>The volumes of the solids that are no part of a block.</summary>
    private static double[] LooseSolids() => OnRhino.Get(() =>
        Doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.Brep | Rhino.DocObjects.ObjectType.Extrusion)
            .Select(o => Brep.TryConvertBrep(o.Geometry)).Select(b => b.IsSolid ? b.GetVolume() : double.NaN).ToArray());

    [Test]
    public void SeveralUndosAndRedosGoThroughEveryState()
    {
        List<string> states = [State()];
        void Step(Action action)
        {
            action();
            AssertRight();
            states.Add(State());
        }
        Step(() => Wall(0, 0, 4, 0));
        Step(() => Wall(4, 0, 4, 3));
        Step(() => Door(1, 0));
        Guid wall = Ids(ObjectKind.Wall)[0];
        Select(wall);
        Step(() => Type("_Move 0,0 0,0.1"));
        Step(() => Type("_Delete"));
        for (int i = states.Count - 2; i >= 0; i--)
        {
            Type("_Undo");
            AssertRight();
            Assert.That(State(), Is.EqualTo(states[i]), $"back to state {i}");
        }
        for (int i = 1; i < states.Count; i++)
        {
            Type("_Redo");
            AssertRight();
            Assert.That(State(), Is.EqualTo(states[i]), $"again to state {i}");
        }
    }

    [TestCase("off", TestName = "AWallOnALayerThatIsOffStillJoinsAndIsCut")]
    [TestCase("locked", TestName = "AWallOnALockedLayerStillJoinsAndIsCut")]
    public void HiddenWallsStillWork(string how)
    {
        Guid hidden = Wall(0, 0, 4, 0);
        OnRhino.Do(() =>
        {
            int other = Doc.Layers.Add("Other", System.Drawing.Color.Red);
            Rhino.DocObjects.RhinoObject item = Doc.Objects.FindId(hidden);
            item.Attributes.LayerIndex = other;
            item.CommitChanges();
            Rhino.DocObjects.Layer layer = Doc.Layers[other];
            (layer.IsVisible, layer.IsLocked) = (how != "off", how == "locked");
        });
        AssertRight();
        OneAction(() => Type("_-Wall 4,0 4,3 _Enter _Enter"));
        AssertVolume(hidden, FourMetreWall);
        OneAction(() => Type($"_-Door {DoorSize} 2,0 2,1 _Enter"));
        AssertVolume(hidden, FourMetreWall - DoorOpening);
    }
}