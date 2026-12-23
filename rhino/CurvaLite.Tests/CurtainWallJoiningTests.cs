using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Curtain walls that end in one point, and curtain walls near ordinary walls, doors and windows.</summary>
public sealed class CurtainWallJoiningTests : CurtainWallsTest
{
    [Test]
    public void TwoInOnePointShareTheirCorner()
    {
        Guid first = Curtain("0,0", "6,0"), second = default;
        double apart = Volume(first);
        OneAction(() => second = Curtain("6,0", "6,4"));
        Assert.That(Volume(first), Is.Not.EqualTo(apart).Within(1e-6));
        // Their fronts meet outside, and nothing sticks out.
        AssertBox(first, new(0, -Half, 0), new(6 + Half, Half, 3), 0.15);
        Assert.That(Box(first).Max.X, Is.EqualTo(6 + Half).Within(1e-5));
        Assert.That(Box(second).Max, Is.EqualTo(new Point3d(6 + Half, 4, 3)).Using<Point3d>((a, b) => a.DistanceTo(b) < 1e-5));
        Assert.That(Overlap(first, second), Is.LessThan(1e-6));
        // Turning the second away takes the corner apart, and so does deleting it.
        Activate("Top");
        Select(second);
        OneAction(() => Type("_MoveObjectPoint _StartPoint 7,0"));
        AssertVolume(first, apart);
        Type("_Undo");
        Select(second);
        OneAction(() => Type("_Delete"));
        AssertVolume(first, apart);
    }

    [Test]
    public void OnesThatAreNotAlikeStayApart()
    {
        Guid first = Curtain("0,0", "6,0");
        double apart = Volume(first);
        Guid second = Curtain("6,0", "6,4", "_Height=4");
        AssertVolume(first, apart);
        OneAction(() => PanelTests.Change(ObjectKind.CurtainWall, [second], "height", "Automatic"));
        Assert.That(Volume(first), Is.Not.EqualTo(apart).Within(1e-6));
        OneAction(() => Curtain("6,0", "9,-3"));
        AssertVolume(first, apart);
    }

    [Test]
    public void OrdinaryWallsAreNotJoinedOrCut()
    {
        Guid along = Wall(0, 0, 6, 0), corner = Wall(6, 0, 6, 4);
        double[] before = [Volume(along), Volume(corner)];
        Guid on = Curtain("0,0", "6,0"), through = Curtain("5,2", "8,2"), at = Curtain("6,0", "9,-2", "_Alignment=Left");
        Assert.That(new[] { Volume(along), Volume(corner) }, Is.EqualTo(before).Within(1e-9));
        AssertBox(on, new(0, -Half, 0), new(6, Half, 3));
        AssertBox(through, new(5, 2 - Half, 0), new(8, 2 + Half, 3));
        double[] curtains = [Volume(on), Volume(through), Volume(at)];
        // A new wall through them changes none of them either.
        Wall(3, -3, 3, 3);
        Assert.That(new[] { Volume(on), Volume(through), Volume(at) }, Is.EqualTo(curtains).Within(1e-9));
    }

    [TestCase("Door")]
    [TestCase("Opening")]
    [TestCase("Window")]
    public void DoorsOpeningsAndWindowsGoIntoACurtainWall(string name)
    {
        ObjectKind kind = Enum.Parse<ObjectKind>(name);
        Guid wall = Curtain("0,0", "6,0");
        double before = Volume(wall);
        Type(kind == ObjectKind.Opening ? $"_-Opening {OpeningSize} 3,0 _Enter" : $"_-{kind} {DoorSize} 3,0 2,1 _Enter");
        AssertRight();
        Assert.That(Ids(kind), Has.Length.EqualTo(1), "one is made");
        // No ordinary wall is there, so the placed object is in the curtain wall and cuts it.
        Assert.That(Ids(kind).Select(Host), Is.All.Null);
        Assert.That(Ids(kind).Select(CurtainHost), Is.All.EqualTo(wall));
        Assert.That(Volume(wall), Is.Not.EqualTo(before).Within(1e-6));
        AssertBox(wall, new(0, -Half, 0), new(6, Half, 3));
    }

    /// <summary>The volume that the parts of two blocks share.</summary>
    private static double Overlap(Guid a, Guid b) => OnRhino.Get(() =>
    {
        Brep[] Solids(Guid id)
        {
            Rhino.DocObjects.InstanceObject block = (Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(id);
            return [.. block.InstanceDefinition.GetObjects().Select(p => p.Geometry).OfType<Brep>().Select(s =>
            {
                Brep placed = s.DuplicateBrep();
                placed.Transform(block.InstanceXform);
                return placed;
            })];
        }
        double all = 0;
        foreach (Brep first in Solids(a))
        {
            foreach (Brep second in Solids(b).Where(s => BoundingBox.Intersection(s.GetBoundingBox(true), first.GetBoundingBox(true)).IsValid))
            {
                all += (Brep.CreateBooleanIntersection(first, second, 1e-4) ?? []).Sum(s => s.GetVolume());
            }
        }
        return all;
    });
}
