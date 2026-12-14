using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, live sections and drawings show of curtain walls. A plan cuts at 1.4 m.</summary>
public sealed class CurtainWallViewTests : CurtainWallsTest
{
    /// <summary>The middle of the panes, across the curtain wall.</summary>
    private const double Pane = -0.065;

    [Test]
    public void APlanDrawingFillsTheMullionsAndThePanesThatItCuts()
    {
        Guid wall = Curtain("0,0", "6,0");
        // The zero of the drawing is the corner of its area, so everything is 1 m further than in the model.
        Guid plan = Plan(-1, -1, 8, 4, 10, 0);
        Assert.That((IsFilled(plan, 4, 1.05), IsFilled(plan, 4.7, 1 + Pane)), Is.EqualTo((true, true)), "a mullion and a pane");
        Assert.That(IsFilled(plan, 4.7, 1.05), Is.False, "behind the pane");
        Assert.That(HasLine(plan, PartKind.Cut, 4, 1 + Half), "the back of a mullion");
        Assert.That(HasLine(plan, PartKind.Beyond, 4.7, 1.071), "the transom at the floor");
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        PanelTests.Change(CurvaLite.ObjectKind.CurtainWall, [wall], "alignment", "Left");
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    [Test]
    public void AFloorPlanShowsWhatTheCutLeaves()
    {
        Guid wall = Curtain("0,0", "6,0");
        Show("Top", new BoundingBox(2.8, -0.3, 0, 4, 0.3, 3));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        Assert.That(IsSeen("Top", new Point3d(3, 0.05, 1.4), "Wireframe"), "a mullion");
        Assert.That(IsSeen("Top", new Point3d(3.7, Pane, 1.4), "Wireframe"), "a pane");
        Assert.That(IsSeen("Top", new Point3d(3.7, 0.04, 1.4), "Wireframe"), Is.False, "the transom under it has only its edges");
        OnRhino.Do(() => Doc.Objects.Hide(wall, true));
        Assert.That(IsSeen("Top", new Point3d(3, 0.05, 1.4), "Wireframe"), Is.False);
    }

    [Test]
    public void ASectionFillsWhatItCutsAndShowsTheRestBehind()
    {
        Curtain("0,0", "6,0", "_Style=Glass_with_spandrels");
        Line(3.7, -1, 3.7, 4, 7, 0, "A");
        // It looks along x, so y goes to the left, from 4 at the left of the drawing.
        Guid across = SectionOf("A", 10, 0);
        Assert.That((IsFilled(across, 4 - Pane, 1.5), IsFilled(across, 3.95, 0.025), IsFilled(across, 3.95, 2.975)), Is.EqualTo((true, true, true)), "pane and transoms");
        Assert.That(IsFilled(across, 3.95, 1.5), Is.False, "behind the pane");
        Assert.That(HasLine(across, PartKind.Beyond, 4 - Half, 1.5), "the next mullion");
        Assert.That(IsFilled(across, 4 - Pane, 0.5), "the glass of the spandrel");
        Assert.That(IsFilled(across, 3.97, 0.5), "the panel behind it");
        Line(-1, 0.05, 8, 0.05, 3, -3, "B");
        // This one looks at the front side from behind, so x goes to the left, from 8 at the left of the drawing.
        Guid along = SectionOf("B", 10, 5);
        Assert.That((IsFilled(along, 5, 1.5), IsFilled(along, 4.3, 0.025), IsFilled(along, 4.3, 1.5)), Is.EqualTo((true, true, false)), "mullion, transom, pane");
        Section(Ids(ObjectKind.Section)[0], p => p.Set());
        string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
        OnRhino.Do(() => View(view).ActiveViewport.ZoomBoundingBox(new BoundingBox(3.6, -0.3, 2.7, 3.8, 0.3, 3.1)));
        foreach (string mode in new[] { "Wireframe", "Shaded", "Technical" })
        {
            Assert.That(IsSeen(view, new Point3d(3.7, 0.04, 2.975), mode), mode);
        }
    }
}
