using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The cells of a curtain wall style counted by a number or a width, as typed in its window.</summary>
public sealed class CurtainWallGridTests : CurtainWallsTest
{
    [Test]
    public void TheCellsCanBeCountedAcrossAndUpInTheWindow()
    {
        Guid wall = Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("across", "count");
            w.Type("across_number", "4");
            Assert.That(draft.Error, Is.Null);
            w.Type("up", "count");
            w.Type("up_number", "2");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(StyleNamed(Glass).Grid!.Across, Is.EqualTo(new CurtainWallDivide("count", Number: 4)));
        Assert.That(StyleNamed(Glass).Grid!.Up, Is.EqualTo(new CurtainWallDivide("count", Number: 2)));
        Assert.That(Panels(wall), Has.Length.GreaterThan(0));
    }

    [Test]
    public void ACellWidthAndWhereTheCellsStartAreTypedInTheWindow()
    {
        Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("across", "size");
            w.Type("across_size", "2");
            w.Type("across_from", "end");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(StyleNamed(Glass).Grid!.Across, Is.EqualTo(new CurtainWallDivide("size", Size: 2, From: "end")));
    }

    [Test]
    public void TheModuleAndTheStoreysComeBackWhenChosen()
    {
        Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, _) => w.Type("across", "count")));
        Assert.That(StyleNamed(Glass).Grid, Is.Not.Null);
        OneAction(() => InWindow((w, _) => w.Type("across", "module")));
        Assert.That(StyleNamed(Glass).Grid, Is.Null, "no grid left when no direction is counted");
    }
}
