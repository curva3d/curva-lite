using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The volume and area of what is in a wall, its position picked in the model, a leaf turned round by its style, and the handle of a window.</summary>
public sealed class DoorMoreTests : WindowsTest
{
    private static double LeafSide(Guid door) => PartsOf(door, "Leaf").Aggregate(BoundingBox.Empty, BoundingBox.Union).Center.Y;

    private static double HandleHeight(Guid window) => PartsOf(window, "Hardware").Aggregate(BoundingBox.Empty, BoundingBox.Union).Center.Z;

    [Test]
    public void ALeafThatItsStyleTurnsRoundOpensToTheOtherSide()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Edit(Edits.Change(ObjectKind.Door, [door], "aperture", 0));
        double plain = LeafSide(door);
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("invert_opening", "Yes");
            Assert.That(draft.Error, Is.Null);
        });
        double turned = LeafSide(door);
        Assert.That(Math.Abs(plain - turned), Is.GreaterThan(0.02), $"{plain} {turned}");
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).InvertOpening, Is.True);
        AssertRight();
    }

    [Test]
    public void TheHandleOfAWindowCanBeCountedFromTheMiddleOrTheTopOfTheLeaf()
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        InWindow((w, draft) =>
        {
            w.Type("handle", "Yes");
            w.Type("handle_height", "0");
        });
        double middle = HandleHeight(window);
        InWindow((w, draft) =>
        {
            w.Type("handle_from", "top");
            w.Type("handle_height", "0.1");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(HandleHeight(window), Is.GreaterThan(middle + 0.1), "near the top");
        Assert.That(((WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window).Single(s => s.Name == OneLeaf)).HandleFrom, Is.EqualTo("top"));
        AssertRight();
    }

    private static double AcrossOf(Guid id, params string[] names)
    {
        BoundingBox box = names.SelectMany(n => PartsOf(id, n)).Aggregate(BoundingBox.Empty, BoundingBox.Union);
        return box.Center.Y;
    }

    [TestCase("centre")]
    [TestCase("exterior")]
    public void TheLeavesOfADoorStandWhereTheStyleSays(string place)
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Edit(Edits.Change(ObjectKind.Door, [door], "aperture", 0));
        double interior = AcrossOf(door, "Leaf");
        double frame = AcrossOf(door, "Frame");
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("leaf_place", place);
            Assert.That(draft.Error, Is.Null);
        });
        double moved = AcrossOf(door, "Leaf");
        double wanted = place == "centre" ? frame : 2 * frame - interior;
        Assert.That(moved, Is.EqualTo(wanted).Within(0.002), $"{place}: {interior} {frame}");
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).LeafPlace, Is.EqualTo(place));
        AssertRight();
    }

    [Test]
    public void TheLeavesOfAWindowStandInTheMiddleWhenTheStyleSaysSo()
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        double frame = AcrossOf(window, "Frame");
        InWindow((w, draft) =>
        {
            w.Type("leaf_place", "centre");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(AcrossOf(window, "Sash"), Is.EqualTo(frame).Within(0.002));
        AssertRight();
    }

    [Test]
    public void AWindowStyleCanLeaveOutTheGlassAndItsFrame()
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        Assert.That(PartsOf(window, "Glazing"), Is.Not.Empty);
        InWindow((w, draft) =>
        {
            w.Type("glass", "No");
            w.Type("glass_frame", "No");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(PartsOf(window, "Glazing"), Is.Empty);
        Assert.That(PartsOf(window, "Sash"), Is.Empty);
        Assert.That(PartsOf(window, "Frame"), Is.Not.Empty);
        AssertRight();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TheFrameOfADoorIsDeletedAfterAQuestion(bool yes)
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Assert.That(PartsOf(door, "Stop"), Is.Empty, "with its frame, the stop is a part of it");
        int frame = PartsOf(door, "Frame").Length;
        Assert.That(frame, Is.GreaterThan(0));
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d) { Ask = text => text == "Leave the frame out of this style?" && yes }, (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("frame", "No");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(PartsOf(door, "Frame"), Has.Length.EqualTo(yes ? 0 : frame));
        Assert.That(PartsOf(door, "Stop"), yes ? Is.Not.Empty : Is.Empty, "the stop stays");
        Assert.That(PartsOf(door, "Leaf"), Is.Not.Empty);
        AssertRight();
    }

    [Test]
    public void TheFrameOfAWindowCanFollowTheWall()
    {
        Wall(0, 0, 6, 0);
        Guid window = Window(3, 0);
        double before = Frame(window).Diagonal.Y;
        InWindow((w, draft) =>
        {
            w.PartList!.Choose("Frame");
            Assert.That(w.IsShown("frame_depth"), Is.True);
            w.Type("frame_follows", "Yes");
            Assert.That(draft.Error, Is.Null);
            Assert.That(w.IsShown("frame_depth"), Is.False, "the wall gives the depth now");
        });
        Assert.That(Frame(window).Diagonal.Y, Is.GreaterThan(before + 0.05), $"{before}");
        AssertRight();
    }
}
