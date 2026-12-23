using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Spaces, as docs/behaviour/16-spaces.md says: making and changing them.</summary>
public sealed class SpaceTests : SpacesTest
{
    [Test]
    public void ItFillsTheRoomAroundTheClick()
    {
        Walls(0, 0, 6, 4);
        Door(3, 0);
        Guid space = default;
        OneAction(() => space = Space(2, 2, "_Style=Room"));
        ShownSizes sizes = Known(space).Sizes!;
        Assert.That(new[] { sizes.Area!.Value, sizes.Perimeter!.Value, sizes.Volume }, Is.EqualTo(new[] { SixByFour, 18.8, SixByFour * 3 }).Within(1e-6));
        Assert.That(Hatched(space), Is.EqualTo(SixByFour).Within(1e-4));
        Assert.That(Label(space), Is.EqualTo(new[] { "New space", "21.09 m²" }), "a room starts as New space, and its area is the second line");
        Assert.That(PartsOf(space, "Label"), Is.Not.Empty.And.All.InstanceOf<Hatch>(), "letters that layouts do not enlarge");
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(space).Attributes.LayerIndex].FullPath), Is.EqualTo("Spaces"));
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(space).Attributes.GetUserString("CurvaLiteSpace")), Is.Not.Null);
    }

    [Test]
    public void TheBuiltAreaGoesUpToTheOuterSideOfTheWalls()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_AreaType=Built");
        Assert.That(Area(space), Is.EqualTo(6.3 * 4.3).Within(1e-6));
        string before = State();
        OnRhino.Do(() => Assert.That(new SettingsPage(ObjectKind.Space).Settings.Control("area_type"), Is.InstanceOf<Label>(), "it cannot be typed"));
        Assert.That(PanelTests.Shown(ObjectKind.Space, [space], "area_type"), Is.EqualTo("Built"));
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void OneCommandFillsSeveralRoomsAndEscKeepsThem()
    {
        Walls(0, 0, 6, 4);
        Wall(3, 0, 3, 4);
        OneAction(() => Type("_-Space 1,1 _Enter 5,1 _Enter _Enter"));
        Assert.That(Ids(ObjectKind.Space).Select(Area), Is.All.EqualTo(2.7 * 3.7).Within(1e-6));
        string before = State();
        Type("_-Space !");
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void CurtainWallsAndColumnsCloseARoomAndAColumnInItIsLeftOut()
    {
        Walls(0, 0, 6, 4);
        Guid column = Column(3, 2);
        BoundingBox box = Box(column);
        Guid space = Space(1, 1, "_Style=Room");
        double taken = (box.Max.X - box.Min.X) * (box.Max.Y - box.Min.Y);
        Assert.That(Area(space), Is.EqualTo(SixByFour - taken).Within(1e-4));
        Assert.That(Hatched(space), Is.EqualTo(SixByFour - taken).Within(1e-3));
        Wall(20, 0, 20, 4);
        Wall(20, 4, 26, 4);
        Wall(26, 4, 26, 0);
        Make("_-CurtainWall 20,0 26,0 _Enter", ObjectKind.CurtainWall);
        Assert.That(Area(Space(22, 2)), Is.GreaterThan(20).And.LessThan(23));
    }

    [Test]
    public void ARoomThatIsNotClosedGivesASpaceWithoutAHatch()
    {
        Wall(0, 0, 6, 0);
        Wall(6, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        Assert.That(History, Does.Contain("Nothing closes off this room"));
        Assert.That((Area(space), Known(space).Sizes!.Perimeter!.Value, Known(space).Sizes!.Volume), Is.EqualTo((0.0, 0.0, 0.0)));
        Assert.That(PartsOf(space, "Hatch"), Is.Empty);
        Assert.That(Label(space), Is.EqualTo(new[] { "New space", "0 m²" }));
        // It is filled when the room is closed later.
        Wall(6, 4, 0, 4);
        Wall(0, 4, 0, 0);
        OneAction(() => Type("_UpdateSpaces"));
        Assert.That(Area(space), Is.EqualTo(SixByFour).Within(1e-6));
    }

    [Test]
    public void AClickInAWallIsRefusedAndTheCommandGoesOn()
    {
        Walls(0, 0, 6, 4);
        Type("_-Space 3,0 2,2 _Enter _Enter");
        Assert.That(History, Does.Contain("Click inside a room"));
        AssertRight();
        Assert.That(Ids(ObjectKind.Space), Has.Length.EqualTo(1));
    }

    [Test]
    public void TheHeightIsThatOfItsLevelOrThreeMetres()
    {
        Walls(0, 0, 6, 4);
        Assert.That(Number(Space(2, 2), "height"), Is.EqualTo(3).Within(1e-9));
        AddLevel(4.2);
        Guid space = Space(2, 2, "_Elevation=0.5");
        Assert.That((Number(space, "elevation"), Number(space, "height")), Is.EqualTo((0.5, 3.7)).Using<double>((a, b) => Math.Abs(a - b) < 1e-9 ? 0 : 1));
        Assert.That(Number(Space(2, 2, "_Height=2.5"), "height"), Is.EqualTo(2.5).Within(1e-9));
    }

    [Test]
    public void EachClosedFlatCurveGivesOneAndTheRestIsSkipped()
    {
        Guid[] curves = OnRhino.Get(() => new[]
        {
            Doc.Objects.AddPolyline([new(0, 0, 3), new(6, 0, 3), new(6, 4, 3), new(0, 4, 3), new(0, 0, 3)]),
            Doc.Objects.AddCircle(new Circle(new Point3d(20, 0, 0), 2)),
            Doc.Objects.AddLine(new Point3d(0, 9, 0), new Point3d(4, 9, 0)),
            Doc.Objects.AddPolyline([new(30, 0, 0), new(36, 0, 1), new(36, 4, 1), new(30, 0, 0)]),
        });
        Type($"_-Space _FromCurves _SelID {curves[0]} _Enter _SelID {curves[1]} _Enter _SelID {curves[2]} _SelID {curves[3]} _Enter");
        AssertRight();
        Assert.That(History, Does.Contain("1 curve that is not closed").And.Contain("1 curve that is not level"));
        Guid[] spaces = Ids(ObjectKind.Space);
        Assert.That(spaces.Select(Area).Order(), Is.EqualTo(new[] { 4 * Math.PI, 24 }).Within(0.02));
        Guid square = spaces.Single(s => Area(s) > 20), round = spaces.Single(s => Area(s) < 20);
        Assert.That(Number(square, "elevation"), Is.EqualTo(3).Within(1e-9));
        Assert.That(HandleNames(square), Is.EqualTo(new[] { "SpaceLabel", "Corner1", "Corner2", "Corner3", "Corner4" }));
        Assert.That(HandleNames(round), Is.EqualTo(new[] { "SpaceLabel" }), "a circle has no corners");
        Assert.That(curves.All(Exists), "the curves stay");
    }

    [Test]
    public void ASurfaceGivesOneWithItsHoles()
    {
        Guid surface = OnRhino.Get(() =>
        {
            Curve outer = new Rectangle3d(Plane.WorldXY, 6, 4).ToNurbsCurve();
            Curve hole = new Rectangle3d(Plane.WorldXY, new Point3d(1, 1, 0), new Point3d(2, 2, 0)).ToNurbsCurve();
            return Doc.Objects.AddBrep(Brep.CreatePlanarBreps([outer, hole], 1e-3)![0]);
        });
        Guid space = default;
        OneAction(() => space = Make($"_-Space _Style=Room _FromSurfaces _SelID {surface} _Enter _Enter", ObjectKind.Space));
        Assert.That(Area(space), Is.EqualTo(23).Within(1e-6));
        Assert.That(Hatched(space), Is.EqualTo(23).Within(1e-3));
        Assert.That(HandleNames(space), Does.Contain("Hole1Corner1"));
        Activate("Top");
        Select(space);
        OneAction(() => Type("_MoveObjectPoint _Corner3 8,4"));
        Assert.That(Area(space), Is.EqualTo(27).Within(1e-6));
    }

    [Test]
    public void TheTwoControlPointsChangeTheRoomAndTheLabel()
    {
        Walls(0, 0, 6, 4);
        Wall(4, 0, 4, 4);
        Guid space = Space(1, 2);
        Assert.That(HandleNames(space), Is.EqualTo(new[] { "SpacePoint", "SpaceLabel" }));
        Activate("Top");
        Select(space);
        double[] label = Known(space).SpaceHandles!.Label;
        OneAction(() => Type("_MoveObjectPoint _SpaceLabel 2,3"));
        Assert.That(Known(space).SpaceHandles!.Label, Is.EqualTo(new[] { 2.0, 3, 0 }).Within(1e-9));
        Assert.That(Area(space), Is.EqualTo(3.7 * 3.7).Within(1e-6));
        Select(space);
        OneAction(() => Type("_MoveObjectPoint _SpacePoint 5,2"));
        Assert.That(Area(space), Is.EqualTo(1.7 * 3.7).Within(1e-6));
        Assert.That(Known(space).SpaceHandles!.Label, Is.EqualTo(new[] { 6.0, 3, 0 }).Within(1e-9), "the label keeps its place beside the point");
        string before = State();
        Select(space);
        Type("_MoveObjectPoint _SpacePoint 4,2");
        Assert.That(History, Does.Contain("Click inside a room"));
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(label[0], Is.EqualTo(1).Within(1e-9));
    }

    [Test]
    public void MovingOrCopyingItToAnotherRoomFillsThatRoom()
    {
        Walls(0, 0, 6, 4);
        Wall(4, 0, 4, 4);
        Guid space = Space(1, 2, "_Style=Room");
        Select(space);
        OneAction(() => Type("_Move 0,0 4,0"));
        Assert.That(Area(space), Is.EqualTo(1.7 * 3.7).Within(1e-6));
        Select(space);
        OneAction(() => Type("_Copy 4,0 0,0 _Enter"));
        Guid copy = Ids(ObjectKind.Space).Single(s => s != space);
        Assert.That((Area(copy), Area(space)), Is.EqualTo((3.7 * 3.7, 1.7 * 3.7)).Using<double>((a, b) => Math.Abs(a - b) < 1e-6 ? 0 : 1));
        OneAction(() => PanelTests.Change(ObjectKind.Space, [copy], "name", "Kitchen"));
        Assert.That((Label(copy)[0], Label(space)[^1]), Is.EqualTo(("Kitchen", "6.29 m²")));
        Select(space);
        OneAction(() => Type("_Move 0,0 20,0"));
        Assert.That(Area(space), Is.Zero, "outside every room");
        Select(copy);
        OneAction(() => Type("_Delete"));
    }

    [TestCase("_Rotate 0,0 37", TestName = "RotatingARoomWithItsSpace")]
    [TestCase("_Mirror _Copy=_No 0,9 7,11", TestName = "MirroringARoomWithItsSpace")]
    [TestCase("_Move 0,0 10,3,2", TestName = "MovingARoomWithItsSpace")]
    public void MovedWithTheWalls(string command)
    {
        Guid[] walls = Walls(0, 0, 6, 4);
        Guid space = Space(2, 2);
        Select([.. walls, space]);
        OneAction(() => Type(command));
        Assert.That(Area(space), Is.EqualTo(SixByFour).Within(1e-5));
        Select(space);
        OneAction(() => Type("_Delete"));
    }

    [Test]
    public void ItFollowsWallsOnlyWhenItIsUpdated()
    {
        Guid[] walls = Walls(0, 0, 6, 4);
        Guid space = Space(2, 2);
        Guid own = OnRhino.Get(() => Doc.Objects.AddRectangle(new Rectangle3d(new Plane(new Point3d(20, 0, 0), Vector3d.ZAxis), 2, 2)));
        Guid drawn = Make($"_-Space _FromCurves _SelID {own} _Enter _Enter", ObjectKind.Space);
        Activate("Top");
        Select(walls[1]);
        Type("_Move 0,0 1,0");
        AssertRight();
        Assert.That(Area(space), Is.EqualTo(SixByFour).Within(1e-6));
        Select();
        OneAction(() => Type("_UpdateSpaces"));
        Assert.That(Area(space), Is.Not.EqualTo(SixByFour).Within(1e-3));
        Assert.That(Area(drawn), Is.EqualTo(4).Within(1e-9));
        Select(drawn);
        Type("_UpdateSpaces");
        Assert.That(History, Does.Contain("outline of their own"));
    }

    [Test]
    public void AnotherOutlineKeepsEverythingElse()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2);
        PanelTests.Change(ObjectKind.Space, [space], "name", "Kitchen");
        Guid curve = OnRhino.Get(() => Doc.Objects.AddRectangle(new Rectangle3d(new Plane(new Point3d(20, 0, 1), Vector3d.ZAxis), 2, 3)));
        Activate("Top");
        Select(space);
        OneAction(() => Type($"_SpaceSetOutline _FromCurve _SelID {curve}"));
        Assert.That(OnRhino.Get(() => Rhino.Commands.Command.InCommand()), Is.False, "one curve is enough, without Enter");
        Assert.That((Area(space), Number(space, "elevation"), Label(space)[0]), Is.EqualTo((6.0, 0.0, "Kitchen")).Using<double>((a, b) => Math.Abs(a - b) < 1e-6 ? 0 : 1));
        Assert.That(HandleNames(space), Has.Length.EqualTo(5));
        OneAction(() => Type("_SpaceSetOutline 3,3"));
        Assert.That(Area(space), Is.EqualTo(SixByFour).Within(1e-6));
        Assert.That(HandleNames(space), Has.Length.EqualTo(2));
    }

    [Test]
    public void ThePanelChangesThemAndShowsTheirSizes()
    {
        Walls(0, 0, 6, 4);
        Walls(10, 0, 6, 4);
        Guid[] spaces = [Space(2, 2, "_Style=Room"), Space(12, 2, "_Style=Room")];
        string Shown(string key) => PanelTests.Shown(ObjectKind.Space, [spaces[1]], key);
        void Set(string key, string typed) => OneAction(() => PanelTests.Change(ObjectKind.Space, spaces, key, typed));
        Assert.That((Shown("area"), Shown("perimeter"), Shown("volume"), Shown("area_type")), Is.EqualTo(("21.09 m²", "18.800 m", "63.27 m³", "Usable")));
        Set("height", "2.5");
        Assert.That(Shown("volume"), Is.EqualTo("52.725 m³"));
        Set("name", "Office");
        Set("description", "For two");
        Set("tag", "1.04");
        Assert.That(Label(spaces[0]), Is.EqualTo(new[] { "Office", "21.09 m²" }));
        Set("style", Lined);
        Set("elevation", "0.5");
        Assert.That(Box(spaces[1]).Min.Z, Is.EqualTo(0.5).Within(0.01));
        Set("link_to_level", "No");
        // Without a height, it goes up to the next level again.
        Set("height", "");
        Assert.That(spaces.Select(s => Number(s, "height")), Is.All.EqualTo(3).Within(1e-9));
        AddLevel(2.9);
        Set("height", "Automatic");
        Assert.That(spaces.Select(s => Number(s, "height")), Is.All.EqualTo(2.4).Within(1e-9));
    }

    [Test]
    public void ItStaysFlatAndItsPreviewShowsTheRoom()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2);
        string before = State();
        Select(space);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            preview.Show(SpaceEdits.Add(Guid.NewGuid(), SpaceEdits.Room([1, 1]), 0, SpatialElements.Around(Doc), SettingField.Starting(ObjectKind.Space)));
            Assert.That(preview.Last!.Objects.Single().Lines.Single(), Has.Length.EqualTo(5), "the outline of the room");
            Assert.That(preview.Last!.Objects.Single().Details, Is.Not.Empty, "its label");
            Assert.That(preview.Shapes.Select(s => s.Part).OfType<Rhino.Geometry.Hatch>().Count(), Is.GreaterThan(4), "the floor and the letters are filled");
            Assert.That(preview.Shapes.Select(s => s.Part.GetBoundingBox(s.Place)).Max(b => b.Max.X), Is.GreaterThan(5.5), "the whole room");
        });
        Assert.That(State(), Is.EqualTo(before));
    }
}
