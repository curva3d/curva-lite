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
}
