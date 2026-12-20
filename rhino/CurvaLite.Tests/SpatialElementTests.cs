using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Other objects in the model that close off rooms with <c>SpatialElementSet</c>.</summary>
public sealed class SpatialElementTests : SpacesTest
{
    private static Guid Add(Func<Guid> add) => OnRhino.Get(add);

    private static RoomBarrier[] Outline(Guid id) => OnRhino.Get(() => SpatialElements.Of(Doc.Objects.FindId(id), 1));

    /// <summary>Three walls, and a space that is open at the side where x is 6.</summary>
    private Guid OpenRoom()
    {
        Wall(6, 0, 0, 0);
        Wall(0, 0, 0, 4);
        Wall(0, 4, 6, 4);
        Guid space = Space(2, 2);
        Assert.That(Area(space), Is.Zero);
        return space;
    }

    private void SetAndUnset(Guid space, Guid element, double area)
    {
        Select(element);
        OneAction(() => Type("_SpatialElementSet"));
        Assert.That(Area(space), Is.EqualTo(area).Within(0.01));
        Select(element);
        OneAction(() => Type("_SpatialElementUnset"));
        Assert.That(Area(space), Is.Zero);
    }

    [Test]
    public void ASolidClosesARoomAlsoWithADoorInIt()
    {
        Guid space = OpenRoom();
        // A wall from 5.8 to 6 with a hole for a door.
        Guid solid = Add(() => Doc.Objects.AddBrep(Brep.CreateBooleanDifference(
            new Box(new BoundingBox(5.8, -0.5, 0, 6, 4.5, 3)).ToBrep(), new Box(new BoundingBox(5, 1, -1, 7, 2, 2)).ToBrep(), 0.001)[0]));
        SetAndUnset(space, solid, (5.8 - 0.15) * 3.7);
    }

    [Test]
    public void ALineASurfaceAMeshAndABlockDoTheSame()
    {
        Guid space = OpenRoom();
        double area = (5.8 - 0.15) * 3.7;
        SetAndUnset(space, Add(() => Doc.Objects.AddLine(new Point3d(5.8, -1, 0), new Point3d(5.8, 5, 0))), area);
        SetAndUnset(space, Add(() => Doc.Objects.AddSurface(Surface.CreateExtrusion(new LineCurve(new Point3d(5.8, -1, 0), new Point3d(5.8, 5, 0)), new Vector3d(0, 0, 3)))), area);
        SetAndUnset(space, Add(() => Doc.Objects.AddMesh(Mesh.CreateFromBox(new BoundingBox(5.8, -1, 0, 6, 5, 3), 1, 1, 1))), area);
        SetAndUnset(space, Add(() =>
        {
            int block = Doc.InstanceDefinitions.Add("Shelf", "", Point3d.Origin, [new Box(new BoundingBox(0, 0, 0, 0.2, 6, 2)).ToBrep()]);
            return Doc.Objects.AddInstanceObject(block, Transform.Translation(5.8, -1, 0));
        }), area);
        Arc arc = new(new Point3d(5.5, -0.5, 0), new Point3d(7, 2, 0), new Point3d(5.5, 4.5, 0));
        Select(Add(() => Doc.Objects.AddArc(arc)));
        OneAction(() => Type("_SpatialElementSet"));
        Assert.That(Area(space), Is.GreaterThan(area + 1).And.LessThan(6.85 * 3.7));
    }

    [Test]
    public void ARailingOfCurvaLiteCanCloseARoomButOneWallIsNoChoice()
    {
        Guid space = OpenRoom();
        Guid railing = Make("_-Railing 6,-0.5 6,4.5 _Enter _Enter", ObjectKind.Railing);
        Select(railing);
        OneAction(() => Type("_SpatialElementSet"));
        Assert.That(Area(space), Is.GreaterThan(20), "its top rail closes off the room, seen from above");
        Select(Ids(ObjectKind.Wall)[0]);
        string before = State();
        Type("_SpatialElementSet _Enter");
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void ARoundSolidHasAnOutlineThatIsNearEnoughAndARingHasAHole()
    {
        Guid round = Add(() => Doc.Objects.AddBrep(new Cylinder(new Circle(Point3d.Origin, 1), 3).ToBrep(true, true)));
        RoomBarrier outline = Outline(round).Single();
        Assert.That((outline.Low, outline.High, outline.Lines.Length), Is.EqualTo((0.0, 3.0, 0)));
        double[][] ring = outline.Rings.Single();
        Assert.That(ring.Select(p => Math.Sqrt((p[0] * p[0]) + (p[1] * p[1]))), Is.All.EqualTo(1).Within(1e-3));
        Assert.That(ring, Has.Length.GreaterThan(30));
        Guid pipe = Add(() => Doc.Objects.AddBrep(Brep.CreateBooleanDifference(
            new Box(new BoundingBox(10, 0, 0, 15, 5, 3)).ToBrep(), new Box(new BoundingBox(10.3, 0.3, -1, 14.7, 4.7, 4)).ToBrep(), 0.001)[0]));
        Assert.That(Outline(pipe).Single().Rings, Has.Length.EqualTo(2));
        Select(pipe);
        Type("_SpatialElementSet");
        Assert.That(Area(Space(12, 2)), Is.EqualTo(4.4 * 4.4).Within(1e-4));
    }

    [Test]
    public void ItStaysSetWhenItIsCopiedSavedAndInAnotherUnit()
    {
        Guid space = OpenRoom();
        Guid box = AddBox(5.8, -0.5, 0, 6, 4.5, 3);
        Select(box);
        Type("_SpatialElementSet");
        double area = Area(space);
        string file = File("spatial.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(Rhino.UnitSystem.Meters);
        Open(file);
        Type("_UpdateSpaces");
        Assert.That(Area(space), Is.EqualTo(area).Within(1e-9));
        Select(box);
        Type("_Move 0,0 1,0");
        Select();
        Type("_UpdateSpaces");
        Assert.That(Area(space), Is.Zero.Or.GreaterThan(area));
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(Rhino.UnitSystem.Millimeters, true));
        OnRhino.WaitUntilIdle();
        Select(box);
        Type("_Move 0,0 -1000,0");
        Select();
        Type("_UpdateSpaces");
        AssertRight();
        Assert.That(Area(space), Is.EqualTo(area).Within(1e-6));
    }
}
