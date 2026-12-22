using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Add and subtract boundary of a roof: as far as a roof of one rectangle allows (docs/behaviour/14-roofs.md).</summary>
public sealed class RoofAreaTests : SlabsTest
{
    private Guid Roof(double x1, double y1, double x2, double y2) =>
        Make($"_-Roof {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Roof);

    private void Area(string command, Guid roof, Guid curve)
    {
        Select();
        Type($"_-{command} _SelID {roof} _Enter _SelID {curve} _Enter");
    }

    [Test]
    public void AnAreaThatMakesALongerRectangleIsAddedAndTheCurveStays()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        Guid curve = Square(5, 0, 9, 4);
        OneAction(() => Area("RoofAdd", roof, curve));
        Assert.That(Volume(roof), Is.GreaterThan(before), History);
        Assert.That(Exists(curve), "the curve stays");
    }

    [Test]
    public void AnAreaThatMakesAnLIsRefusedWithAWordAboutRectanglesAndTheRoofStays()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        Area("RoofAdd", roof, Square(5, 0, 9, 2));
        Assert.That(Volume(roof), Is.EqualTo(before).Within(1e-9));
        Assert.That(History, Does.Contain("not be a rectangle"));
        Assert.That(History, Does.Not.Contain("OPO"));
    }

    [Test]
    public void AStripAtTheEdgeIsTakenAway()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        Guid curve = Square(4, -1, 7, 5);
        OneAction(() => Area("RoofSubtract", roof, curve));
        Assert.That(Volume(roof), Is.LessThan(before), History);
    }
}
