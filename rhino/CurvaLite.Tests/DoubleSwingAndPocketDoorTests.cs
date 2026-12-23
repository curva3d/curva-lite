using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Doors whose style is double swing or pocket: the style window keeps the choice, and a door of that style has its parts.</summary>
public sealed class DoubleSwingAndPocketDoorTests : WindowsTest
{
    [Test]
    public void ADoubleSwingStyleMakesADoorWithLeavesAndAFrame()
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("opening", "double_swing");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).Opening, Is.EqualTo("double_swing"));
        // Two leaves need a clear width that OPO accepts for each leaf.
        Guid door = Make($"_-Door _Width=1.6 _Height=2.1 {Text(2)},0 {Text(2)},1 _Enter", ObjectKind.Door);
        Assert.That(PartsOf(door, "Leaf"), Is.Not.Empty, "a double swing door has its leaves");
        Assert.That(PartsOf(door, "Frame"), Is.Not.Empty, "a double swing door has its frame");
        AssertRight();
    }

    [Test]
    public void APocketStyleMakesADoorWithALeaf()
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("opening", "pocket");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).Opening, Is.EqualTo("pocket"));
        Guid door = Door(2, 0);
        Assert.That(PartsOf(door, "Leaf"), Is.Not.Empty, "a pocket door has its leaf");
        AssertRight();
    }
}
