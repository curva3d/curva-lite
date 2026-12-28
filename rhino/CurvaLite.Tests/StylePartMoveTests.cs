using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The arrows Up and Down of the shared list of a style's parts: they are there only where the list can move its parts.</summary>
public sealed class StylePartMoveTests : WindowsTest
{
    private static readonly StylePartEntry[] PartEntries = [new("Rail", []), new("Post", []), new("Baluster", [])];

    [Test]
    public void TheArrowsOfAMovableListAreEnabledOnlyWhereThePartCanGo()
    {
        OnRhino.Do(() =>
        {
            List<(int Index, bool Up)> moved = [];
            StylePartList list = new(PartEntries, _ => true, (_, _) => { }, () => { }, (index, up) => moved.Add((index, up)));
            Assert.That(list.Moves, Is.EqualTo((false, true)), "the first part can only go down");
            list.Choose("Post");
            Assert.That(list.Moves, Is.EqualTo((true, true)), "a middle part can go either way");
            list.Choose("Baluster");
            Assert.That(list.Moves, Is.EqualTo((true, false)), "the last part can only go up");
            list.MoveChosen(true);
            Assert.That(moved, Is.EqualTo(new[] { (2, true) }), "the move goes to the chosen part's number");
        });
    }

    [Test]
    public void AListWithoutAMoveHasNoArrows()
    {
        OnRhino.Do(() =>
        {
            StylePartList list = new(PartEntries, _ => true, (_, _) => { }, () => { });
            Assert.That(list.Moves, Is.EqualTo((false, false)), "a list whose order is fixed shows no arrows");
            list.Choose("Post");
            Assert.That(list.Moves, Is.EqualTo((false, false)));
        });
    }
}
