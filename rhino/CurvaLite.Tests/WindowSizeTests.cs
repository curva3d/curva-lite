using CurvaLite.Model;
using CurvaLite.UI;
using NUnit.Framework;
using CurvaLite.Core;

namespace CurvaLite.Tests;

/// <summary>A window style has named sizes beside its own, and a window takes one by its Profile.</summary>
public sealed class WindowSizeTests : WindowsTest
{
    [Test]
    public void ASizeOfAWindowStyleIsChosenInTheProfileAndATypedWidthMakesItOther()
    {
        Wall(0, 0, 6, 0);
        InWindow((w, _) =>
        {
            w.Select(OneLeaf);
            w.AddSize();
            w.Type("size_name", "Wide");
            w.Type("size_width", "1.8");
            w.Type("size_height", "1");
        });
        NamedSize[] sizes = Starting(OneLeaf).Sizes!;
        Assert.That(sizes.Select(s => (s.Name, s.Width, s.Height)), Is.EqualTo(new[] { ("Wide", 1.8, 1.0) }), "the style's own size is the Default one");
        Guid[] window = [Window(3, 0)];
        Assert.That(PanelTests.Shown(ObjectKind.Window, window, "profile"), Is.EqualTo("Other"), "a window has no profile until it takes one");
        PanelTests.Change(ObjectKind.Window, window, "profile", "Wide");
        Assert.That((PanelTests.Shown(ObjectKind.Window, window, "width"), PanelTests.Shown(ObjectKind.Window, window, "height")), Is.EqualTo(("1.800 m", "1.000 m")));
        Assert.That(PanelTests.Shown(ObjectKind.Window, window, "profile"), Is.EqualTo("Wide"));
        PanelTests.Change(ObjectKind.Window, window, "profile", "Default");
        Assert.That(PanelTests.Shown(ObjectKind.Window, window, "width"), Is.EqualTo("1.200 m"));
        PanelTests.Change(ObjectKind.Window, window, "width", "1.1");
        Assert.That(PanelTests.Shown(ObjectKind.Window, window, "profile"), Is.EqualTo("Other"));
        AssertRight();
    }

    [Test]
    public void AWindowStyleWithoutSizesHasNoMoreInItsFile()
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        string text = OnRhino.Get(() => ObjectRecord.Read(Doc.Objects.FindId(window)!)!.Text);
        Assert.That(text, Does.Not.Contain("profile").And.Not.Contain("sizes"));
        AssertRight();
    }
}
