using CurvaLite.Display;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Leaving out the lines of walls inside the columns that a plan cuts.</summary>
public sealed class ColumnCoverTests : GuidesTest
{
    /// <summary>
    /// The inside of a room whose corners just touch two columns, as Rhino cuts them: in single precision, so the corners differ
    /// by a ten-millionth. Rhino finds where the room starts on one column, but not that its middle touches the other.
    /// </summary>
    [Test]
    public void ARoomThatTouchesColumnsAtTwoCornersKeepsItsLines() => OnRhino.Do(() =>
    {
        PolylineCurve room = new([
            new(6.150000095367432, 7.849999904632568, 0), new(9.850000381469727, 7.849999904632568, 0), new(9.850000381469727, 2.1500000953674316, 0),
            new(6.150000095367432, 2.1500000953674316, 0), new(6.150000095367432, 7.849999904632568, 0)]);
        Curve[] columns =
        [
            new PolylineCurve([
                new(5.989999993642171, 7.8499999046325675, 0), new(5.849999904632568, 7.849999904632568, 0), new(5.849999904632568, 8.009999752044678, 0),
                new(5.849999904632568, 8.149999618530273, 0), new(5.849999969070067, 8.149999618530273, 0), new(6.01000000635783, 8.149999618530273, 0),
                new(6.150000095367432, 8.149999618530273, 0), new(6.150000095367432, 7.989999771118164, 0), new(6.150000095367431, 7.849999904632568, 0),
                new(6.150000030929933, 7.849999904632568, 0), new(5.989999993642171, 7.8499999046325675, 0)]),
            new PolylineCurve([
                new(9.850000381469727, 1.850000023841858, 0), new(9.850000381469727, 2.0100000619888307, 0), new(9.850000381469727, 2.149999982601678, 0),
                new(9.850000381469727, 2.1500000953674316, 0), new(10.009999974568686, 2.150000095367431, 0), new(10.149999618530273, 2.1500000953674316, 0),
                new(10.149999618530273, 1.9900000572204588, 0), new(10.149999618530273, 1.8500001366076113, 0), new(10.149999618530273, 1.8500000238418581, 0),
                new(9.990000025431316, 1.850000023841858, 0), new(9.850000381469727, 1.850000023841858, 0)]),
        ];
        Curve[] left = new ColumnCover(columns, 0.001).Outside(room);
        Assert.That(left.Sum(c => c.GetLength()), Is.EqualTo(room.GetLength()).Within(1e-6), "nothing of the room is inside a column");
    });

    [Test]
    public void APlanDrawingShowsTheInsideOfARoomBetweenColumns()
    {
        Walls(0, 0, 8, 6);
        Wall(4, 0, 4, 6);
        Column(4, 6);
        Column(8, 0);
        // Where a cut face starts can differ each time, so the plan is drawn a few times.
        for (int i = 0; i < 4; i++)
        {
            Guid plan = Plan(-2, -2, 10, 10, 20, 12 * i);
            foreach ((double x, double y) in new[] { (8.0, 2.15), (8.0, 7.85), (9.85, 5.0), (6.15, 5.0) })
            {
                Assert.That(HasLine(plan, CurvaLite.Drawings.PartKind.Cut, x, y), $"the inside of the right room at {x}, {y}, plan {i}");
            }
        }
    }
}
