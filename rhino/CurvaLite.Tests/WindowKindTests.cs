using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>A window whose style is sliding, hung or top and bottom hung: the style window keeps the choice, and a window of that style has its sashes and frame.</summary>
public sealed class WindowKindTests : WindowsTest
{
    [Test]
    public void ASlidingStyleMakesAWindowWithSashesAndAFrame()
    {
        Wall(0, 0, 4, 0);
        InWindow((w, draft) =>
        {
            w.Type("opening", "sliding");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window)[0]).Opening, Is.EqualTo("sliding"));
        Guid window = Window(2, 0);
        Assert.That(PartsOf(window, "Sash"), Is.Not.Empty, "a sliding window has its sashes");
        Assert.That(PartsOf(window, "Frame"), Is.Not.Empty, "a sliding window has its frame");
        AssertRight();
    }

    [Test]
    public void AHungStyleMakesADoubleHungWindowWithSashesAndAFrame()
    {
        Wall(0, 0, 4, 0);
        InWindow((w, draft) =>
        {
            w.Type("opening", "hung");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window)[0]).Opening, Is.EqualTo("hung"));
        Guid window = Window(2, 0);
        Assert.That(PartsOf(window, "Sash"), Is.Not.Empty, "a hung window has its sashes");
        Assert.That(PartsOf(window, "Frame"), Is.Not.Empty, "a hung window has its frame");
        AssertRight();
    }

    [Test]
    public void ATopAndBottomHungStyleMakesAWindowWithSashesAndAFrame()
    {
        Wall(0, 0, 4, 0);
        InWindow((w, draft) =>
        {
            w.Type("opening", "top_bottom_hung");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window)[0]).Opening, Is.EqualTo("top_bottom_hung"));
        Guid window = Window(2, 0);
        Assert.That(PartsOf(window, "Sash"), Is.Not.Empty, "a top and bottom hung window has its sashes");
        Assert.That(PartsOf(window, "Frame"), Is.Not.Empty, "a top and bottom hung window has its frame");
        AssertRight();
    }
}
