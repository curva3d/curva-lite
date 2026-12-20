using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The opening array, as docs/behaviour/24 and 38 say: copies of the openings of one wall in rows and columns.</summary>
public sealed class OpeningArrayTests : MembersTest
{
    [Test]
    public void ThreeAlongAndTwoAboveMakeFiveCopiesInTheWallInOneUndoStep()
    {
        Wall(0, 0, 10, 0);
        Guid window = Make($"_-Window {WindowSize} 3,0 3,1 _Enter", ObjectKind.Window);
        Select(window);
        OneAction(() => Type("_-OpeningArray 3 _Enter 2 _Enter 3,0,0 5,0,0 3,0,0 3,0,1.2"));
        Guid[] windows = Ids(ObjectKind.Window);
        Assert.That(windows, Has.Length.EqualTo(6));
        double[] lefts = [.. windows.Select(w => Math.Round(Box(w).Min.X, 3))];
        Assert.That(lefts.Distinct().Count(), Is.EqualTo(3));
        Assert.That(lefts.Max() - lefts.Min(), Is.EqualTo(4).Within(1e-3));
        double[] bottoms = [.. windows.Select(w => Math.Round(Box(w).Min.Z, 3))];
        Assert.That(bottoms.Max() - bottoms.Min(), Is.EqualTo(1.2).Within(1e-3));
    }

    [Test]
    public void OpeningsOfTwoWallsAreRefused()
    {
        Wall(0, 0, 10, 0);
        Wall(0, 5, 10, 5);
        Guid a = Make($"_-Window {WindowSize} 3,0 3,1 _Enter", ObjectKind.Window);
        Guid b = Make($"_-Window {WindowSize} 3,5 3,6 _Enter", ObjectKind.Window);
        Select(a, b);
        Type("_-OpeningArray 2 _Enter 1 _Enter 3,0,0 5,0,0");
        Assert.That(Ids(ObjectKind.Window), Has.Length.EqualTo(2));
    }
}
