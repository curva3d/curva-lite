using CurvaLite.Display;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Subtract Boundary and Add Boundary of a roof, typed as commands (docs/behaviour/roof-courtyard.md).</summary>
public sealed class RoofBoundaryTests : SlabsTest
{
    private Guid Roof(double x1, double y1, double x2, double y2) =>
        Make($"_-Roof {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Roof);

    private void Boundary(string command, Guid roof, Guid curve)
    {
        Select();
        Type($"_-{command} _SelID {roof} _Enter _SelID {curve} _Enter");
    }

    [Test]
    public void ASubtractBoundaryInsideTheRoofMakesACourtyard()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        Guid curve = Square(2, 1, 4, 3);
        OneAction(() => Boundary("RoofSubtractBoundary", roof, curve));
        Assert.That(Volume(roof), Is.LessThan(before), History);
        Assert.That(Exists(curve), "the curve stays");
    }

    [Test]
    public void AnAddBoundaryFillsTheCourtyardItCovers()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        Guid curve = Square(2, 1, 4, 3);
        Boundary("RoofSubtractBoundary", roof, curve);
        double cut = Volume(roof);
        OneAction(() => Boundary("RoofAddBoundary", roof, curve));
        Assert.That(cut, Is.LessThan(before), History);
        Assert.That(Volume(roof), Is.EqualTo(before).Within(1e-6), History);
    }

    [Test]
    public void ABoundaryBesideTheRoofChangesNothingAndSaysSo()
    {
        Guid roof = Roof(0, 0, 6, 4);
        double before = Volume(roof);
        Boundary("RoofSubtractBoundary", roof, Square(10, 10, 12, 12));
        Assert.That(Volume(roof), Is.EqualTo(before).Within(1e-9));
        Assert.That(History, Does.Contain("beside"));
    }

    [Test]
    public void ARoofWithAHoleShowsCornersOfItsOuterRingAndEachHole()
    {
        Guid roof = Roof(0, 0, 6, 4);
        Boundary("RoofSubtractBoundary", roof, Square(2, 1, 3, 2));
        Select(roof);
        // The roof's height arrow is shown too; only the corners are checked here.
        Handle[] points = OnRhino.Get(() => Handles.Shown(Doc)).Where(p => p.Kind == HandleKind.RoofCorner).ToArray();
        Assert.That(points.Select(p => p.Name), Is.EqualTo(new[]
        {
            "Corner1", "Corner2", "Corner3", "Corner4", "Hole1Corner1", "Hole1Corner2", "Hole1Corner3", "Hole1Corner4",
        }), History);
    }
}
