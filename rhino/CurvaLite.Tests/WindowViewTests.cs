using CurvaLite.Core;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, live sections and drawings show of windows.</summary>
public sealed class WindowViewTests : WindowsTest
{
    [Test]
    public void APlanDrawingShowsTheFrameTheGlassTheSillsAndTheWayItOpens()
    {
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0);
        // The zero of the drawing is the corner of its area, so y is 2 m further than in the model.
        Guid plan = Plan(0, -2, 4, 2, 12, 0);
        Assert.That(IsFilled(plan, 1, 2), "the wall beside it");
        Assert.That(IsFilled(plan, 2, 2.12), Is.False, "the wall is cut");
        Assert.That(IsFilled(plan, 1.435, 2), "the frame");
        Assert.That(IsFilled(plan, 2, 2 + Glass(window)), "the glass");
        Assert.That(HasLine(plan, PartKind.Cut, 1.4, 2.1), "the edge of the hole");
        Assert.That(new[] { PartKind.Beyond, PartKind.Cut }.Any(k => HasLine(plan, k, 2, 2.19)), "the inside sill");
        Assert.That(new[] { PartKind.Beyond, PartKind.Cut }.Any(k => HasLine(plan, k, 2, 1.81)), "the outside sill");
        Curve[] swing = [.. Parts(plan, PartKind.Symbol).Cast<Curve>()];
        Assert.That(swing.Max(c => c.GetBoundingBox(true).Max.Y), Is.GreaterThan(2.9), "the open leaf");
        Assert.That(swing.Min(c => c.GetBoundingBox(true).Min.Y), Is.GreaterThan(1.99), "not on the other side");
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        ChangeWindow(window, "opens_to", "right");
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    private static double Glass(Guid window) => PartsOf(window, "Glazing").Single().Center.Y;

    [TestCase(1.4, TestName = "AWindowAboveTheCutLeavesTheWallWhole")]
    [TestCase(-1.0, TestName = "AWindowBelowTheCutLeavesTheWallWhole")]
    public void NotCut(double elevation)
    {
        Type("_-Wall _Height 5 _Elevation=-1 0,0 4,0 _Enter _Enter");
        Window(2, 0, $"_Elevation={Text(elevation + 1)}");
        AssertRight();
        Guid plan = Plan(0, -2, 4, 2, 12, 0);
        Assert.That((IsFilled(plan, 1, 2), IsFilled(plan, 2, 2), IsFilled(plan, 2, 2.14)), Is.EqualTo((true, true, true)));
        Assert.That(Parts(plan, PartKind.Symbol), Is.Empty);
    }

    [Test]
    public void EachWayOfOpeningShowsInAPlanDrawing()
    {
        Wall(0, 0, 8, 0);
        double[] places = [1, 3, 5, 7];
        foreach (((string _, string hinge, int side, int _), double x) in Ways.Zip(places))
        {
            Window(x, 0, $"_FirstLeaf={(hinge == "start" ? "_Start" : "_End")}", side);
        }
        Guid plan = Plan(0, -2, 8, 2, 12, 0);
        BoundingBox[] lines = [.. Parts(plan, PartKind.Symbol).Select(p => p.GetBoundingBox(true))];
        for (int i = 0; i < 4; i++)
        {
            BoundingBox swing = lines.Where(b => Math.Abs(b.Center.X - places[i]) < 0.7).Aggregate(BoundingBox.Empty, BoundingBox.Union);
            Assert.That((swing.Center.Y - 2) * Ways[i].Out, Is.GreaterThan(0.3), $"{Ways[i]}");
            // The leaf stands straight out of the wall at its hinges.
            BoundingBox leaf = lines.Where(b => Math.Abs(b.Center.X - places[i]) < 0.7).MaxBy(b => b.Max.Y - b.Min.Y);
            Assert.That((leaf.Center.X - places[i]) * Ways[i].Along, Is.GreaterThan(0.4), $"{Ways[i]}");
        }
    }

    [Test]
    public void ASectionDrawingShowsTheFrameTheLeafAndTheGlass()
    {
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0);
        Line(2, -2, 2, 2, 4, 0, "A");
        Guid drawn = SectionOf("A", 12, 0);
        // It looks to a higher x, so the left of the drawing is a higher y. The glass is in the leaf.
        double glass = 2 - Glass(window);
        BoundingBox sash = PartsOf(window, "Sash").MinBy(b => b.Min.Z);
        Assert.That(IsFilled(drawn, glass, 1.6), "the glass");
        Assert.That(IsFilled(drawn, 2 - sash.Center.Y, sash.Center.Z), "the lower edge of the leaf");
        Assert.That(IsFilled(drawn, 2, 0.95), "the frame");
        Assert.That(IsFilled(drawn, 2, 0.5) && IsFilled(drawn, 2, 2.5), "the wall below and above it");
        Assert.That(IsFilled(drawn, 2.12, 1.6), Is.False, "the hole");
    }

    [TestCase("Wireframe")]
    [TestCase("Shaded")]
    public void AFloorPlanCutsItAndShowsTheSwing(string mode)
    {
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0);
        Show("Top", new BoundingBox(0, -1.5, 0, 4, 1.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        double cut = CutOf("Top")!.Value;
        Assert.That(cut, Is.EqualTo(1.4).Within(0.21), "through the window");
        Assert.That(IsSeen("Top", new Point3d(1.435, 0, cut), mode), Is.True, "the frame");
        Assert.That(IsSeen("Top", new Point3d(0.5, 0, cut), mode), Is.True, "the wall");
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Core.CutLines(cut).Single(c => c.Id == window).Lines), Is.Not.Empty);
    }
}
