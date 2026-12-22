using CurvaLite.Core;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, live sections and drawings show of columns and beams.</summary>
public sealed class MemberViewTests : MembersTest
{
    private const string LayeredWall = "_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter";

    /// <summary>The colours of the pixels on a line in the Top view, at the row or column with the most of them.</summary>
    private static System.Drawing.Color[] Along(Line line) => OnRhino.Get(() =>
    {
        RhinoView seen = View("Top");
        seen.ActiveViewport.ConstructionGridVisible = seen.ActiveViewport.ConstructionAxesVisible = false;
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(seen.ActiveViewport.Size, DisplayModeDescription.FindByName("Wireframe"));
        (Point2d from, Point2d to) = (seen.ActiveViewport.WorldToClient(line.From), seen.ActiveViewport.WorldToClient(line.To));
        int count = (int)Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
        bool isAcross = Math.Abs(to.X - from.X) > Math.Abs(to.Y - from.Y);
        // Where a line of one pixel lies exactly is not known.
        return Enumerable.Range(-2, 5).Select(aside => Enumerable.Range(0, count).Select(i => picture.GetPixel(
                (int)(from.X + ((to.X - from.X) * i / count)) + (isAcross ? 0 : aside),
                (int)(from.Y + ((to.Y - from.Y) * i / count)) + (isAcross ? aside : 0))).ToArray())
            .OrderByDescending(row => row.Distinct().Count()).First();
    });

    private static int Colours(Point3d from, Point3d to) => Along(new Line(from, to)).Distinct().Count();

    [TestCase(false, false, TestName = "AFloorPlanLeavesOutTheLinesOfAWallInAColumn")]
    [TestCase(true, false, TestName = "AFloorPlanLeavesOutTheLinesOfASelectedWallInAColumn")]
    [TestCase(false, true, TestName = "AFloorPlanLeavesOutTheLinesOfAWallInASelectedColumn")]
    public void ColumnInWall(bool isWallSelected, bool isColumnSelected)
    {
        Guid wall = Make(LayeredWall, ObjectKind.Wall);
        Guid column = Column(2, 0, "_Width=0.6 _Depth=0.6");
        // Since 0.1.4 a column and a wall that look the same lose the line between them: here they are made to look different, as the test
        // is about the line of the column in the wall.
        Material(column, "Column");
        Show("Top", new BoundingBox(1.4, -0.5, 0, 2.6, 0.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select(isWallSelected ? [wall] : isColumnSelected ? [column] : []);
        Assert.That(IsSeen("Top", new Point3d(2.1, 0.24, 1.4), "Wireframe"), Is.True, "the column is filled");
        Assert.That(Colours(new(1.55, -0.25, 1.4), new(1.55, 0.25, 1.4)), Is.GreaterThan(1), "the lines of the wall beside the column");
        Assert.That(Colours(new(2.1, -0.25, 1.4), new(2.1, 0.25, 1.4)), Is.EqualTo(1), "no line of the wall in the column");
        Select();
        OnRhino.Do(() => Doc.Objects.Delete(column, true));
        Assert.That(Colours(new(2.1, -0.25, 1.4), new(2.1, 0.25, 1.4)), Is.GreaterThan(1), "they are there again without it");
    }

    [TestCase(false, TestName = "ABeamAboveTheCutIsADashDotLine")]
    [TestCase(true, TestName = "ASelectedBeamAboveTheCutIsADashDotLine")]
    public void Above(bool isSelected)
    {
        AddLevel(3);
        Guid[] beams = [Beam("0,0,2.7", "4,0,2.7"), Beam("0,1,1.6", "4,1,1.6"), Beam("0,2,6", "4,2,6")];
        Show("Top", new BoundingBox(-0.5, -0.5, 0, 4.5, 2.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select(isSelected ? beams : []);
        System.Drawing.Color[] above = Along(new Line(0.5, 0, 0, 3.5, 0, 0));
        Assert.That(above.Zip(above.Skip(1)).Count(p => p.First != p.Second), Is.GreaterThan(10), "dashes and dots");
        Assert.That(IsSeen("Top", new Point3d(2, 1.05, 1.4), "Wireframe"), Is.True, "a beam that is cut is filled");
        Assert.That(Colours(new(0.5, 2, 0), new(3.5, 2, 0)), Is.EqualTo(1), "a beam of the next level is not shown");
        OnRhino.Do(() => Doc.Objects.Hide(beams[0], true));
        Assert.That(Colours(new(0.5, 0, 0), new(3.5, 0, 0)), Is.EqualTo(1), "nor one that is hidden");
    }

    [Test]
    public void ASlopingBeamAboveTheCutIsDashedOverItsWholeLength()
    {
        AddLevel(6);
        Beam("0,0,3", "4,0,4.5");
        Show("Top", new BoundingBox(-0.5, -0.5, 0, 4.5, 2.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        foreach (double x in new[] { 0.3, 1.3, 2.3, 3.0 })
        {
            Assert.That(Colours(new(x, 0, 0), new(x + 0.7, 0, 0)), Is.GreaterThan(1), $"at {x}");
        }
    }

    [Test]
    public void ABeamAboveTheCutHasItsPointsInAPlan()
    {
        AddLevel(3);
        Guid above = Beam("0,0,2.7", "4,0,2.7"), next = Beam("0,2,6", "4,2,6");
        Show("Top", new BoundingBox(-0.5, -0.5, 0, 4.5, 2.5, 1));
        Select(above);
        int plain = OnRhino.Get(() => Display.Handles.Shown(Doc, View("Top").ActiveViewport).Length);
        Assert.That(plain, Is.GreaterThan(1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(OnRhino.Get(() => Display.Handles.Shown(Doc, View("Top").ActiveViewport).Length), Is.EqualTo(plain));
        Select(next);
        Assert.That(OnRhino.Get(() => Display.Handles.Shown(Doc, View("Top").ActiveViewport).Length), Is.Zero, "a beam of the next level is not there");
    }

    [Test]
    public void ABeamAboveTheCutCanBeClicked()
    {
        AddLevel(3);
        Guid above = Beam("0,0,2.7", "4,0,2.7"), other = Beam("0,1,2.7", "4,1,2.7"), next = Beam("0,2,6", "4,2,6");
        Show("Top", new BoundingBox(-0.5, -0.5, 0, 4.5, 2.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        Guid[] Click(double y, int keys = 0)
        {
            RhinoView view = OnRhino.Get(() => View("Top"));
            System.Drawing.Point place = MouseMessages.Pixel(view, new Point3d(0.6, y, 2.7));
            MouseMessages.Drag(view, place, place, keys);
            return OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray());
        }
        Assert.That(Click(0), Is.EqualTo(new[] { above }));
        Assert.That(Click(0), Is.EqualTo(new[] { above }), "it stays selected");
        Assert.That(Click(1, 4), Is.EquivalentTo(new[] { above, other }), "Shift adds");
        Assert.That(Click(0, 8), Is.EqualTo(new[] { other }), "Ctrl takes away");
        Assert.That(Click(0.5), Is.Empty, "beside the lines");
        Assert.That(Click(2), Is.Empty, "a beam of the next level");
        OnRhino.Do(() => Doc.Objects.Lock(above, true));
        Assert.That(Click(0), Is.Empty, "a locked one");
        Assert.That(Exists(next), Is.True);
    }

    [Test]
    public void APlanDrawingShowsAColumnInAWallAndABeamAbove()
    {
        Make(LayeredWall, ObjectKind.Wall);
        Guid column = Column(2, 0, "_Width=0.6 _Depth=0.6");
        Beam("2,0,2.9", "2,3,2.9");
        // The zero of the drawing is the corner of its area, so everything is 1 m further than in the model.
        Guid plan = Plan(-1, -1, 5, 4, 10, 0);
        Assert.That((IsFilled(plan, 3, 1), IsFilled(plan, 3, 1.25), IsFilled(plan, 3, 1.4)), Is.EqualTo((true, true, false)));
        Assert.That(HasLine(plan, PartKind.Cut, 2, 1.175), "the edge of the wall");
        Assert.That(HasLine(plan, PartKind.Cut, 3, 1.175), Is.False, "that edge in the column");
        Assert.That(HasLine(plan, PartKind.Cut, 3, 1.3), "the edge of the column");
        Assert.That(HasLine(plan, PartKind.Cut, 2.7, 1.1), Is.False, "the edge of the column in the wall, as both look the same (docs/behaviour/27)");
        Curve[] layers = [.. Parts(plan, PartKind.Layer).Cast<Curve>()];
        Assert.That(layers, Is.Not.Empty);
        Assert.That(layers.Select(l => Math.Round(l.GetLength(), 3)), Is.All.EqualTo(1.7), "from the ends of the wall to the column");
        Curve above = Parts(plan, PartKind.Above).Cast<Curve>().Single();
        Assert.That(new[] { above.PointAtStart, above.PointAtEnd }.OrderBy(p => p.Y).Select(p => (Math.Round(p.X, 5), Math.Round(p.Y, 5))),
            Is.EqualTo(new[] { (3.0, 1.0), (3.0, 4.0) }));
        Assert.That(OnRhino.Get(() => Doc.Linetypes[Placed(plan).Block.InstanceDefinition.GetObjects()
            .Single(p => p.Attributes.Name == "Above").Attributes.LinetypeIndex].Name), Is.EqualTo("DashDot"));
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        OnRhino.Do(() => Doc.Objects.Delete(column, true));
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    [Test]
    public void ARoundColumnInAWallIsDrawnWhole()
    {
        Make(LayeredWall, ObjectKind.Wall);
        Edit(Edits.AddStyle(new ProfileStyle(
            "column", "Round", new Profile("circle", 0.5, 0.5, 0.008, 0.012, 0.008), "steel", 3), ObjectKind.Column));
        // The same as above: the column keeps its line in the wall because it has a material of its own.
        Material(Column(2, 0, "_Style=Round"), "Column");
        Guid plan = Plan(-1, -1, 5, 2, 10, 0);
        Assert.That(HasLine(plan, PartKind.Cut, 3, 1.175), Is.False, "the edge of the wall in the column");
        Assert.That(HasLine(plan, PartKind.Cut, 3, 1.25), "the edge of the column");
        double half = Math.Sqrt((0.25 * 0.25) - (0.175 * 0.175));
        double length = Parts(plan, PartKind.Cut).Cast<Curve>().Sum(c => c.GetLength());
        foreach (Curve c in Parts(plan, PartKind.Cut).Cast<Curve>())
        {
            TestContext.Out.WriteLine($"cut part: length {c.GetLength():F4}, from {c.PointAtStart} to {c.PointAtEnd}, closed {c.IsClosed}");
        }
        Assert.That(length, Is.EqualTo((2 * (4 - (2 * half))) + (2 * 0.35) + (Math.PI * 0.5)).Within(0.01));
    }

    [Test]
    public void BeamsOfTheSameStyleThatJoinHaveNoLineBetweenThem()
    {
        Beam("0,0,1.6", "2,0,1.6");
        Beam("2,0,1.6", "4,0,1.6");
        Beam("4,0,1.6", "6,0,1.6", "_Style=IPE_270");
        Guid plan = Plan(-1, -1, 8, 2, 12, 0);
        Assert.That(HasLine(plan, PartKind.Cut, 3, 1.05), Is.False, "the same style");
        Assert.That(HasLine(plan, PartKind.Cut, 5, 1.1), "another style");
    }

    [Test]
    public void ASectionShowsColumnsAndBeams()
    {
        Column(1, 0);
        Beam("3,-1,3", "3,4,3");
        Line(-1, 0, 5, 0, 3, 6, "A");
        Guid drawn = SectionOf("A", 10, 0);
        Assert.That((IsFilled(drawn, 2, 1.5), IsFilled(drawn, 4, 2.75), IsFilled(drawn, 4, 1)), Is.EqualTo((true, true, false)));
        Assert.That(HasLine(drawn, PartKind.Cut, 1.85, 1.5));
        Section(Ids(ObjectKind.Section).Single(), p => p.Set());
        string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
        foreach (string mode in new[] { "Wireframe", "Shaded", "Technical" })
        {
            Assert.That(IsSeen(view, new Point3d(1.05, 0, 1.4), mode), Is.True, "column, " + mode);
            Assert.That(IsSeen(view, new Point3d(3.05, 0, 2.7), mode), Is.True, "beam, " + mode);
        }
    }
}
