using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>A slope for each edge of a roof: pick the edge, type its angle, Enter finishes (docs/behaviour/14-roofs.md).</summary>
public sealed class RoofEdgeSlopesTests : SlabsTest
{
    private Guid Roof(double x1, double y1, double x2, double y2) =>
        Make($"_-Roof {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Roof);

    private void EdgeSlopes(Guid roof, string answers)
    {
        Select();
        // One roof is picked by its id alone, so the answers follow it without an Enter of their own.
        Type($"_-RoofEdgeSlopes _SelID {roof} {answers}");
    }

    [Test]
    public void AnEdgeClickedAndGivenAShallowerAngleLowersTheRoof()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        // The edge along the bottom of the roof, clicked at its middle, at 10 degrees, then Enter to finish.
        // A space submits a typed point or angle, as in the roof tests; the last Enter finishes the edges.
        OneAction(() => EdgeSlopes(roof, "3,0,0 10 _Enter"));
        Assert.That(Volume(roof), Is.LessThan(before), History);
        Assert.That(Exists(roof), "the roof stays");
    }

    [Test]
    public void AnotherRunKeepsTheEdgesThatWereSetBefore()
    {
        Guid together = Roof(0, 0, 6, 4), apart = Roof(20, 0, 26, 4);
        EdgeSlopes(together, "3,0,0 10 3,4,0 20 _Enter");
        EdgeSlopes(apart, "23,0,0 10 _Enter");
        EdgeSlopes(apart, "23,4,0 20 _Enter");
        Assert.That(Volume(apart), Is.EqualTo(Volume(together)).Within(1e-6), History);
        // An edge that is clicked again takes its new slope.
        double before = Volume(apart);
        EdgeSlopes(apart, "23,4,0 10 _Enter");
        Assert.That(Volume(apart), Is.LessThan(before), History);
    }

    [Test]
    public void EnterAtOnceChangesNothing()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        EdgeSlopes(roof, "_Enter");
        Assert.That(Volume(roof), Is.EqualTo(before).Within(1e-9), History);
    }

    [Test]
    public void APointFarFromTheRoofIsNoEdge()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        EdgeSlopes(roof, "40,40,0 _Enter");
        Assert.That(History, Does.Contain("not near an edge of the roof"));
        Assert.That(Volume(roof), Is.EqualTo(before).Within(1e-9));
        EdgeSlopes(roof, "40,40,0 3,0,0 10 _Enter");
        Assert.That(Volume(roof), Is.LessThan(before), "the next point still counts");
    }
}
