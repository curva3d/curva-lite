using CurvaLite.Display;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// Where a wall is cut by a column, the outline of the wall and that of the column lie on each other. The line is drawn once,
/// by the column, so the wall leaves it out. Here that is tried with the shapes that can meet: the same polygon, a true arc
/// against a polygon, and polygons with fewer and more sides.
/// </summary>
public sealed class ColumnCoverGeometryTests
{
    private const double Radius = 0.25, Half = 0.175, Tolerance = 0.001;

    private static Point3d OnCircle(double degrees) =>
        new(2 + (Radius * Math.Cos(degrees * Math.PI / 180)), Radius * Math.Sin(degrees * Math.PI / 180), 0);

    /// <summary>The outline of a column of this many sides, closed.</summary>
    private static PolylineCurve Column(int sides) =>
        new(Enumerable.Range(0, sides + 1).Select(i => OnCircle(360.0 * (i % sides) / sides)));

    /// <summary>The wall to the left of the column: a rectangle with the left arc of the column as its right side.</summary>
    private static (Curve Loop, double Arc) LeftOfColumn(Func<Point3d, Point3d, Curve> arc)
    {
        double angle = Math.Asin(Half / Radius) * 180 / Math.PI;
        Point3d low = OnCircle(180 + angle), high = OnCircle(180 - angle);
        Curve side = arc(low, high);
        // The ends of the side are used as they are: a side made of a polygon does not end on the circle.
        Point3d a = side.PointAtStart.Y < side.PointAtEnd.Y ? side.PointAtStart : side.PointAtEnd;
        Point3d b = side.PointAtStart.Y < side.PointAtEnd.Y ? side.PointAtEnd : side.PointAtStart;
        Curve[] parts =
        [
            new LineCurve(new Point3d(0, -Half, 0), a),
            side,
            new LineCurve(b, new Point3d(0, Half, 0)),
            new LineCurve(new Point3d(0, Half, 0), new Point3d(0, -Half, 0)),
        ];
        return (Curve.JoinCurves(parts, 1e-4)[0], side.GetLength());
    }

    private static double Length(IEnumerable<Curve> curves) => curves.Sum(c => c.GetLength());

    private static void AssertDrawnOnce(Curve loop, double arc, int sides, string what)
    {
        ColumnCover cover = new([Column(sides)], Tolerance);
        double whole = loop.GetLength();
        double left = Length(cover.Outside(loop));
        Assert.That(left, Is.EqualTo(whole - arc).Within(0.002), what);
    }

    [TestCase(8)]
    [TestCase(16)]
    [TestCase(32)]
    [TestCase(64)]
    public void TheSamePolygonIsLeftOut(int sides)
    {
        // The wall made of the very corners of the column.
        (Curve loop, double arc) = LeftOfColumn((low, high) =>
        {
            Curve column = Column(sides);
            column.ClosestPoint(low, out double a);
            column.ClosestPoint(high, out double b);
            // The left side runs the long way round in the parameter, so it is taken by its middle.
            Curve[] pieces = column.Split([a, b]);
            return pieces.First(p => p.PointAtNormalizedLength(0.5).X < 2 - Half);
        });
        AssertDrawnOnce(loop, arc, sides, $"{sides} sides, the same corners");
    }

    [TestCase(16)]
    [TestCase(32)]
    [TestCase(64)]
    public void ATrueArcAgainstAPolygonIsLeftOut(int sides)
    {
        (Curve loop, double arc) = LeftOfColumn((low, high) => new Arc(low, OnCircle(180), high).ToNurbsCurve());
        AssertDrawnOnce(loop, arc, sides, $"a true arc against {sides} sides");
    }

    [Test]
    public void AWallThatOnlyTouchesTheColumnKeepsItsLines()
    {
        // The wall ends at the column: the end line is no part of the column's outline.
        Curve loop = new PolylineCurve([new(0, -Half, 0), new(1.5, -Half, 0), new(1.5, Half, 0), new(0, Half, 0), new(0, -Half, 0)]);
        ColumnCover cover = new([Column(32)], Tolerance);
        Assert.That(Length(cover.Outside(loop)), Is.EqualTo(loop.GetLength()).Within(1e-6));
    }
}
