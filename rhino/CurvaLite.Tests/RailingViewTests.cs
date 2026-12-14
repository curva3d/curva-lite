using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, live sections and drawings show of railings. A plan cuts at 1.4 m.</summary>
public sealed class RailingViewTests : RailingsTest
{
    /// <summary>The middle of the sixth baluster of three metres.</summary>
    private const double Baluster = 5 * 3 / 26.0;

    [TestCase(0, TestName = "APlanDrawingShowsARailingUnderTheCutFromAbove")]
    [TestCase(1, TestName = "APlanDrawingFillsThePostsAndBalustersThatItCuts")]
    [TestCase(1.5, TestName = "APlanDrawingLeavesOutARailingAboveTheCut")]
    public void PlanDrawing(double elevation)
    {
        Railing("0,0 3,0", $"_Elevation={Text(elevation)}");
        // The zero of the drawing is the corner of its area, so everything is 1 m further than in the model.
        Guid plan = Plan(-1, -1, 5, 4, 10, 0);
        Assert.That(IsFilled(plan, 2, 1), Is.EqualTo(elevation == 1), "a post");
        Assert.That(IsFilled(plan, 1 + Baluster, 1), Is.EqualTo(elevation == 1), "a baluster");
        Assert.That(IsFilled(plan, 1 + Baluster + 0.05, 1), Is.False, "between two balusters");
        Assert.That(HasLine(plan, PartKind.Cut, 2, 1.025), Is.EqualTo(elevation == 1), "the edge of a post");
        Assert.That(HasLine(plan, PartKind.Beyond, 1 + Baluster + 0.05, 1.025), Is.EqualTo(elevation == 0), "the side of the top rail");
        Assert.That(Parts(plan, PartKind.Above), Is.Empty);
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
    }

    [Test]
    public void APlanDrawingShowsTheBarsUnderTheCut()
    {
        Guid railing = Railing("0,0 3,0", "_Style=Horizontal_bars _Elevation=0.9");
        Guid plan = Plan(-1, -1, 5, 4, 10, 0);
        Assert.That((IsFilled(plan, 2, 1), IsFilled(plan, 2.5, 1)), Is.EqualTo((true, false)), "a post and a bar");
        Assert.That(HasLine(plan, PartKind.Beyond, 2.5, 1.008), "the side of the bars");
        PanelTests.Change(CurvaLite.ObjectKind.Railing, [railing], "alignment", "Left");
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    [Test]
    public void AFloorPlanShowsWhatTheCutLeaves()
    {
        Guid railing = Railing("0,0 3,0", "_Elevation=1");
        Show("Top", new BoundingBox(0.8, -0.4, 0, 2, 0.4, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        Assert.That(IsSeen("Top", new Point3d(1, 0, 1.4), "Wireframe"), "a post");
        Assert.That(IsSeen("Top", new Point3d(13 * 3 / 26.0, 0, 1.4), "Wireframe"), "a baluster");
        Assert.That(IsSeen("Top", new Point3d(1.44, 0.025, 1.4), "Wireframe"), Is.False, "the rail above the cut");
        OnRhino.Do(() => Doc.Objects.Hide(railing, true));
        Assert.That(IsSeen("Top", new Point3d(1, 0, 1.4), "Wireframe"), Is.False);
    }

    [Test]
    public void ASectionFillsWhatItCutsAndShowsTheRestBehind()
    {
        Railing(Corner);
        Line(1.5, -1, 1.5, 4, 6, 0, "A");
        // It looks along x, so y goes to the left, from 4 at the left of the drawing.
        Guid across = SectionOf("A", 10, 0);
        Assert.That((IsFilled(across, 4, 0.975), IsFilled(across, 4, 0.5), IsFilled(across, 4.02, 0.5)), Is.EqualTo((true, true, false)), "rail and baluster");
        Assert.That(IsFilled(across, 3, 0.975), Is.False);
        Assert.That(HasLine(across, PartKind.Beyond, 2.5, 1), "the rail of the second stretch");
        Assert.That(HasLine(across, PartKind.Beyond, 1.975, 0.5), "its last post");
        Line(-1, 0, 5, 0, 3, 6, "B");
        Guid along = SectionOf("B", 10, 5);
        Assert.That((IsFilled(along, 2, 0.5), IsFilled(along, 2.2, 0.975), IsFilled(along, 1 + Baluster, 0.5)), Is.EqualTo((true, true, true)));
        Assert.That(IsFilled(along, 1 + Baluster, 0.03), Is.False, "under the balusters");
        Section(Ids(ObjectKind.Section)[0], p => p.Set());
        string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
        foreach (string mode in new[] { "Wireframe", "Shaded", "Technical" })
        {
            OnRhino.Do(() => View(view).ActiveViewport.ZoomBoundingBox(new BoundingBox(1.4, -0.2, 0.8, 1.6, 0.2, 1.1)));
            bool isRail = IsSeen(view, new Point3d(1.5, 0.01, 0.97), mode) || IsSeen(view, new Point3d(1.5, 0, 0.97), mode);
            Assert.That(isRail, Is.True, mode);
        }
    }
}
