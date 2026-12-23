using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>A door whose style is sliding: the style window keeps the choice, and a door of that style has its track and leaf.</summary>
public sealed class SlidingDoorTests : WindowsTest
{
    [Test]
    public void ASlidingStyleMakesADoorWithATrackAndALeaf()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("opening", "sliding");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).Opening, Is.EqualTo("sliding"));
        Assert.That(PartsOf(door, "Track"), Is.Not.Empty, "a sliding door has its track");
        Assert.That(PartsOf(door, "Leaf"), Is.Not.Empty, "a sliding door has its leaf");
        AssertRight();
    }

    [Test]
    public void ASwingStyleHasNoOpeningKindSaved()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).Opening, Is.Null, "swing is left out of the style");
        Assert.That(PartsOf(door, "Leaf"), Is.Not.Empty, "a swing door still has its leaf");
        AssertRight();
    }
}
