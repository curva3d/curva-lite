using CurvaLite.Core;
using CurvaLite.Model;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The 0.1.4 hand test N6: an opening made by typed points on a roof has its outlines 1 m below the roof, so the roof's box
/// is too low. The outlines must lie on the roof, and the box must come from the roof alone.</summary>
public sealed class RoofOpeningHeightTests : MembersTest
{
    private static void GoIntoRoofs(string answer) => InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
    {
        w.Select("Standard");
        w.Type("roofs", answer);
    });

    [Test]
    public void AnOpeningByTypedPointsOnARoofLiesOnTheRoof()
    {
        GoIntoRoofs("Yes");
        Guid roof = Make("_-Roof 0,0 10,6 _Enter", ObjectKind.Roof);
        var before = Box(roof);
        Guid opening = Make($"_-Opening {OpeningSize} 4,1 5,1 _Enter", ObjectKind.Opening);
        var hole = Box(opening);
        var after = Box(roof);
        TestContext.Out.WriteLine($"roof before: z {before.Min.Z:0.###} to {before.Max.Z:0.###}");
        TestContext.Out.WriteLine($"roof after: z {after.Min.Z:0.###} to {after.Max.Z:0.###}");
        TestContext.Out.WriteLine($"opening outlines: z {hole.Min.Z:0.###} to {hole.Max.Z:0.###}");
        Assert.That(hole.Min.Z, Is.GreaterThanOrEqualTo(before.Min.Z - 1e-6), "the outlines must not lie below the roof");
        Assert.That(after.Min.Z, Is.EqualTo(before.Min.Z).Within(1e-6), "the roof's box must not grow by the opening");
        AssertRight();
    }

    [Test]
    public void AnOpeningFromACurveInTheSlopeLiesOnTheRoof()
    {
        GoIntoRoofs("Yes");
        Guid roof = Make("_-Roof 0,0 10,6 _Enter", ObjectKind.Roof);
        double tan = Math.Tan(32.66 * Math.PI / 180);
        Select(Closed(new(4, 1, tan), new(6, 1, tan), new(6, 2, 2 * tan), new(4, 2, 2 * tan)));
        var before = Box(roof);
        double volumeBefore = Volume(roof);
        Guid opening = Make("_-Opening _FromCurves _Enter", ObjectKind.Opening);
        var hole = Box(opening);
        var after = Box(roof);
        TestContext.Out.WriteLine($"curve case roof volume before: {volumeBefore:0.###}");
        // Every part of the roof's block must lie at or above the roof's original bottom: no outline of a cutter may hang below it.
        var below = new List<string>();
        foreach (var o in Doc.Objects)
        {
            if (o is Rhino.DocObjects.InstanceObject io && o.Geometry.GetBoundingBox(true).Min.Z < before.Min.Z - 1e-6)
            {
                foreach (var part in io.InstanceDefinition.GetObjects())
                {
                    var pb = part.Geometry.GetBoundingBox(true);
                    if (pb.Min.Z < before.Min.Z - 1e-6)
                    {
                        below.Add($"{part.ObjectType} z {pb.Min.Z:0.###} to {pb.Max.Z:0.###}");
                    }
                }
            }
        }
        TestContext.Out.WriteLine($"curve case roof before: z {before.Min.Z:0.###} to {before.Max.Z:0.###}");
        TestContext.Out.WriteLine($"curve case roof after: z {after.Min.Z:0.###} to {after.Max.Z:0.###}");
        TestContext.Out.WriteLine($"curve case opening outlines: z {hole.Min.Z:0.###} to {hole.Max.Z:0.###}");
        TestContext.Out.WriteLine($"curve case roof volume before {volumeBefore:0.###} after {Volume(roof):0.###}");
        Assert.That(hole.Min.Z, Is.GreaterThanOrEqualTo(before.Min.Z - 1e-6), "the outlines must not lie below the roof");
        Assert.That(after.Min.Z, Is.EqualTo(before.Min.Z).Within(1e-6), "the roof's box must not grow by the opening");
        Assert.That(below, Is.Empty, "no part of the roof may lie below its bottom: " + string.Join("; ", below));
        AssertRight();
    }
}
