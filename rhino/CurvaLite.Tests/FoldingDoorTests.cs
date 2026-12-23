using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>A door whose style is folding: the style window keeps the choice, and a door of that style has its panels and track.</summary>
public sealed class FoldingDoorTests : WindowsTest
{
    [Test]
    public void AFoldingStyleMakesADoorWithPanelsAndATrack()
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("opening", "folding");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).Opening, Is.EqualTo("folding"));
        // Four panels need a clear width of at least 0.8 m: OPO refuses panels narrower than 200 mm.
        Guid door = Make($"_-Door _Width=1.6 _Height=2.1 {Text(2)},0 {Text(2)},1 _Enter", ObjectKind.Door);
        Assert.That(PartsOf(door, "Panel"), Is.Not.Empty, "a folding door has its panels");
        Assert.That(PartsOf(door, "Track"), Is.Not.Empty, "a folding door has its track");
        AssertRight();
    }
}
