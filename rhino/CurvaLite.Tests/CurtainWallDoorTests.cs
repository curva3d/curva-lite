using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Doors in a curtain wall, placed by the user, moved with the wall, and dragged off it.</summary>
public sealed class CurtainWallDoorTests : CurtainWallsTest
{
    [Test]
    public void ADoorPlacedInACurtainWallGoesWithItWhenTheWallMoves()
    {
        Guid wall = Curtain("0,0", "6,0");
        double before = Volume(wall);
        Guid door = default;
        OneAction(() => door = PlaceDoor());
        // It is in the wall, not in an ordinary wall, and it cuts the wall.
        Assert.That(CurtainHost(door), Is.EqualTo(wall));
        Assert.That(Host(door), Is.Null);
        Assert.That(Volume(wall), Is.Not.EqualTo(before).Within(1e-6));
        // Moving the wall two metres along y takes the door with it.
        BoundingBox doorBefore = Box(door);
        Select(wall);
        OneAction(() => Type("_Move 0,0,0 0,2,0 _Enter"));
        Assert.That(CurtainHost(door), Is.EqualTo(wall));
        AssertBox(wall, new(0, 2 - Half, 0), new(6, 2 + Half, 3));
        BoundingBox doorAfter = Box(door);
        Assert.That(doorAfter.Min.Y, Is.EqualTo(doorBefore.Min.Y + 2).Within(1e-3), "the door moved with the wall");
        // Undoing the move puts the wall and the door back.
        Type("_Undo");
        AssertBox(wall, new(0, -Half, 0), new(6, Half, 3));
        Assert.That(CurtainHost(door), Is.EqualTo(wall));
    }

    [Test]
    public void ADoorDraggedOffACurtainWallIsSetFree()
    {
        Guid wall = Curtain("0,0", "6,0");
        double uncut = Volume(wall);
        Guid door = default;
        OneAction(() => door = PlaceDoor());
        Assert.That(CurtainHost(door), Is.EqualTo(wall));
        // Dragged ten metres off the wall, the door is in no wall, and the wall is as it was.
        Select(door);
        OneAction(() => Type("_Move 0,0,0 0,10,0 _Enter"));
        Assert.That(CurtainHost(door), Is.Null);
        Assert.That(Volume(wall), Is.EqualTo(uncut).Within(1e-6), "the wall is uncut again");
        // Undoing the drag puts it back in the wall.
        Type("_Undo");
        Assert.That(CurtainHost(door), Is.EqualTo(wall));
    }

    /// <summary>A door placed by its command in a curtain wall: a point for the place and one for its opening side.</summary>
    private Guid PlaceDoor() => Make($"_-Door {DoorSize} 3,0 2,1 _Enter", ObjectKind.Door);
}
