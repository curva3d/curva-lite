using System.Text.Json.Nodes;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Leaves that slide or hang at the top or the bottom, handles, cut depth, and windows from curves.</summary>
public sealed class WindowKindTests : WindowsTest
{
    private static Guid Add(Curve curve) => OnRhino.Get(() => Doc.Objects.AddCurve(curve));

    [TestCase("awning")]
    [TestCase("tilt")]
    [TestCase("sliding_start")]
    [TestCase("sliding_end")]
    public void ALeafCanBeOfEveryKindAndTheWindowStillFillsItsHole(string kind)
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        InWindow((w, draft) =>
        {
            w.Type("leaf_1", kind);
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window).Single(s => s.Name == OneLeaf)).Leaves, Is.EqualTo(new[] { kind }));
        AssertVolume(wall, (6 * 0.3 * 2.7) - WindowOpening);
        Assert.That(PartsOf(window, "Sash"), Is.Not.Empty);
    }

    [Test]
    public void AHandleIsOnlyThereWhenTheStyleHasOne()
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        // The starting style of VisualARQ 3.2 has a handle, so the style is made without one first.
        Assert.That(PartsOf(window, "Hardware"), Is.Not.Empty);
        InWindow((w, draft) => w.Type("handle", "No"));
        Assert.That(PartsOf(window, "Hardware"), Is.Empty);
        InWindow((w, draft) =>
        {
            w.Type("handle", "Yes");
            w.Type("handle_height", "1.1");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(PartsOf(window, "Hardware"), Is.Not.Empty);
    }

    [Test]
    public void ACutDepthOfNoneLeavesTheWallWholeBehindTheWindow()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        PanelTests.Change(ObjectKind.Window, [window], "cut_depth", "None");
        AssertVolume(wall, 6 * 0.3 * 2.7);
        Assert.That(PartsOf(window, "Frame"), Is.Not.Empty);
    }

    [Test]
    public void EveryKindOfHandleIsMade()
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        InWindow((w, draft) =>
        {
            foreach ((string key, string typed) in new[] { ("handle", "Yes"), ("handle_kind", "knob"), ("handle_plate", "square") })
            {
                w.Type(key, typed);
                Assert.That(draft.Error, Is.Null, key);
            }
        });
        Assert.That(PartsOf(window, "Hardware"), Has.Length.AtLeast(2), "a plate and a knob");
        InWindow((w, draft) =>
        {
            w.Type("handle_kind", "embedded");
            w.Type("handle_plate", "rectangle");
            w.Type("handle_plate_direction", "level");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(PartsOf(window, "Hardware"), Has.Length.AtLeast(2));
    }

    [Test]
    public void ACutDepthLeavesTheRestOfTheWallStanding()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        ChangeWindow(window, "alignment", "exterior");
        double full = Volume(wall);
        ChangeWindow(window, "cut_depth", 0.1);
        Assert.That(Volume(wall), Is.GreaterThan(full + 0.1));
    }

    [Test]
    public void AClosedCurveInAWallGivesAWindowOfItsShape()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid curve = Add(new PolylineCurve([new(2, 0, 1), new(4, 0, 1), new(3, 0, 2.5), new(2, 0, 1)]));
        OneAction(() => Type($"_-Window _FromCurves _SelID {curve} _Enter _Enter"));
        Guid window = Ids(ObjectKind.Window).Single();
        double hole = Volume(wall);
        Assert.That(hole, Is.LessThan(6 * 0.3 * 2.7).And.GreaterThan((6 * 0.3 * 2.7) - 2 * 1.5 * 0.5 * 0.3 - 0.01), "a triangle, not the whole box");
        Assert.That(PartsOf(window, "Frame"), Is.Not.Empty);
        OnRhino.Do(() => Assert.That(Doc.Objects.FindId(curve), Is.Not.Null.And.Property("IsDeleted").False, "the curve stays"));
    }

    [Test]
    public void ACurveThatIsNeitherLevelNorUprightIsRefused()
    {
        Wall(0, 0, 6, 0);
        Guid curve = Add(new PolylineCurve([new(2, 0, 1), new(4, 1, 2), new(3, 0, 3), new(2, 0, 1)]));
        Type($"_-Window _FromCurves _SelID {curve} _Enter _Enter");
        Assert.That(Ids(ObjectKind.Window), Is.Empty);
        Assert.That(History, Does.Contain("neither level nor upright"));
    }
}
