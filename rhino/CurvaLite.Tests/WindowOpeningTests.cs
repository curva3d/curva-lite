using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>An awning or hopper window moves its sash in step with its aperture: an awning up its own height, a hopper down,
/// both a sash thickness out of the frame. Closed, the sash is where OPO makes it.</summary>
public sealed class WindowOpeningTests : WindowsTest
{
    [TestCase("awning", 1.0, TestName = "AnAwningSashGoesUpAsItOpens")]
    [TestCase("hopper", -1.0, TestName = "AHopperSashGoesDownAsItOpens")]
    public void TheSashMovesWithTheAperture(string kind, double direction)
    {
        Wall(0, 0, 4, 0);
        InWindow((w, draft) =>
        {
            w.Type("opening", kind);
            Assert.That(draft.Error, Is.Null);
        });
        Guid closed = Window(1, 0);
        Guid open = Window(3, 0, "_Aperture=100%");
        BoundingBox[] shut = PartsOf(closed, "Sash");
        BoundingBox[] opened = PartsOf(open, "Sash");
        Assert.That(shut, Is.Not.Empty, "the awning or hopper has its sash");
        double height = shut.Max(b => b.Max.Z) - shut.Min(b => b.Min.Z);
        double thickness = shut.Max(b => b.Max.Y) - shut.Min(b => b.Min.Y);
        double rise = opened.Min(b => b.Min.Z) - shut.Min(b => b.Min.Z);
        double step = opened.Min(b => b.Min.Y) - shut.Min(b => b.Min.Y);
        Assert.That(rise, Is.EqualTo(direction * height).Within(0.01), $"the sash moves its own height, {kind}");
        Assert.That(Math.Abs(step), Is.EqualTo(thickness).Within(0.01), "and steps out by its thickness");
        AssertRight();
    }

    [Test]
    public void TheAperturesPropertyOfAPlacedWindowMovesItsSash()
    {
        Wall(0, 0, 4, 0);
        InWindow((w, draft) =>
        {
            w.Type("opening", "awning");
            Assert.That(draft.Error, Is.Null);
        });
        Guid window = Window(2, 0);
        BoundingBox[] shut = PartsOf(window, "Sash");
        ChangeWindow(window, "aperture", 100.0);
        BoundingBox[] opened = PartsOf(window, "Sash");
        Assert.That(opened.Min(b => b.Min.Z), Is.GreaterThan(shut.Min(b => b.Min.Z) + 0.1),
            "the Properties panel's Aperture moves the sash of a placed awning window");
        Assert.That(Record(window).Settings()["aperture"]!.GetValue<double>(), Is.EqualTo(100.0));
        AssertRight();
    }

    [Test]
    public void TheWindowPropertiesListsTheApertures()
    {
        List<string> keys = OnRhino.Get(() => SettingField.Of(ObjectKind.Window).Select(f => f.Key).ToList());
        Assert.That(keys, Does.Contain("aperture"), "a placed window shows Aperture in its Properties");
        Assert.That(keys, Does.Contain("maximum_aperture"));
    }
}
