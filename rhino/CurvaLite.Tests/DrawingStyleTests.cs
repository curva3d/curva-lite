using System.Drawing;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Plan and section drawings with styles, ceiling plans, scale, areas from points, updating by itself and deleting with the line.</summary>
public sealed class DrawingStyleTests : DrawingsTest
{
    private static void InStyles(StylesOf of, Action<DrawingStylesWindow> use) => OnRhino.Do(() =>
    {
        using DrawingStylesWindow window = new(Doc, of);
        use(window);
        window.Write();
    });

    private static RhinoObject[] PartsOfKind(Guid id, PartKind kind) => OnRhino.Get(() =>
        Placed(id).Block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == kind.ToString()).ToArray());

    [Test]
    public void ACeilingPlanAndAScaleAreSettingsOfTheDrawing()
    {
        Wall(0, 0, 4, 0);
        Guid floor = Plan(-1, -1, 5, 5, 10, 0);
        Guid ceiling = Plan(-1, -1, 5, 5, 20, 0, "_PlanType _Scale 2");
        Assert.That(DrawingSetting(ceiling, "plan_type")?.GetValue<string>(), Is.EqualTo("ceiling"), History);
        Assert.That(DrawingSetting(ceiling, "scale")?.GetValue<double>(), Is.EqualTo(2));
        Assert.That(OnRhino.Get(() => Placed(floor).Corners()[1].DistanceTo(Placed(floor).Corners()[0])), Is.EqualTo(6).Within(1e-6));
        Assert.That(OnRhino.Get(() => Placed(ceiling).Corners()[1].DistanceTo(Placed(ceiling).Corners()[0])), Is.EqualTo(12).Within(1e-6));
        Assert.That(Parts(ceiling, PartKind.Cut), Is.Not.Empty);
    }

    [Test]
    public void AnAreaOfPointsHasItsOwnEdge()
    {
        Wall(0, 0, 4, 0);
        Guid plan = Draw("_-PlanDrawing _Points 0,-1 4,-1 4,1 1,1 1,3 0,3 _Enter 10,0");
        Assert.That(Placed(plan).Record.Text, Does.Contain("\"outline\""));
        Assert.That(Parts(plan, PartKind.Boundary).OfType<PolylineCurve>().Single().PointCount, Is.EqualTo(7));
    }

    [Test]
    public void TheStyleOfADrawingChangesWhatItLooksLike()
    {
        Wall(0, 0, 4, 0);
        AddBox(1, 2, 0, 2, 3, 3);
        InStyles(StylesOf.Plan, w =>
        {
            w.New();
            w.Type("cut.colour", "#ff0000");
            w.Type("cut.print_width", "0.8");
            w.Type("colour", "#0000ff");
            Assert.That(w.Message, Is.Empty);
        });
        Guid plan = Plan(-1, -1, 5, 5, 10, 0, "_Style New_style");
        Assert.That(DrawingSetting(plan, "drawing_style")!["name"]!.GetValue<string>(), Is.EqualTo("New style"), History);
        Assert.That(PartsOfKind(plan, PartKind.Cut).Select(p => p.Attributes.PlotWeight).Distinct(), Is.EqualTo(new[] { 0.8 }));
        Assert.That(PartsOfKind(plan, PartKind.Cut).Select(p => p.Attributes.ObjectColor).Distinct(), Is.EqualTo(new[] { Color.FromArgb(255, 0, 0) }));
        Assert.That(PartsOfKind(plan, PartKind.Title).All(p => p.Attributes.ObjectColor == Color.FromArgb(0, 0, 255)));
    }

    [Test]
    public void ADrawingThatUpdatesByItselfDoesSoAndOthersDoNot()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid own = Plan(-1, -1, 5, 5, 10, 0, "_AutoUpdate");
        Guid other = Plan(-1, -1, 5, 5, 20, 0);
        Select(wall);
        Type("_Move 0,0 0,1");
        // It is made again at the end of the command or here, whichever comes first.
        OnRhino.Get(() => AutoUpdate.Run(Doc));
        Assert.That(Note(own), Is.EqualTo("Up to date."));
        Assert.That(Note(other), Does.Contain("Out of date"));
    }

    private static void Settle()
    {
        for (int i = 0; i < 4; i++)
        {
            OnRhino.WaitUntilIdle();
        }
    }

    [Test]
    public void AMoveAndTheDrawingThatFollowedItByItselfAreUndoneAndRedoneTogether()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid own = Plan(-1, -1, 5, 5, 10, 0, "_AutoUpdate");
        Select(wall);
        Type("_Move 0,0 0,1");
        Settle();
        Assert.That(Note(own), Is.EqualTo("Up to date."), "the drawing was made again at idle");
        Assert.That(Box(wall).Min.Y, Is.GreaterThan(0.1), "moved");
        double moved = Box(wall).Min.Y;
        Type("_Undo");
        Settle();
        Assert.That(Box(wall).Min.Y, Is.EqualTo(moved - 1).Within(1e-6), "one Undo takes the move back, not only the drawing");
        Assert.That(Note(own), Is.EqualTo("Up to date."), "and the drawing is not made again in a record of its own");
        Type("_Redo");
        Settle();
        Assert.That(Box(wall).Min.Y, Is.EqualTo(moved).Within(1e-6), "Redo is not lost");
        Assert.That(Note(own), Is.EqualTo("Up to date."));
        Type("_Undo");
        Settle();
        Assert.That(Box(wall).Min.Y, Is.EqualTo(moved - 1).Within(1e-6), "and it can be undone again");
    }

    [Test]
    public void MakingABlockOfASectionLineKeepsItsDrawing()
    {
        Guid line = Line(0, 0, 4, 0, 2, 3, "A");
        Wall(0, 1, 4, 1);
        SectionOf("A", 10, 0);
        Assert.That(Drawings(), Has.Length.EqualTo(1));
        Select(line);
        Type("_-Block Held 0,0,0 _Enter");
        Assert.That(Drawings(), Has.Length.EqualTo(1), History);
    }

    [Test]
    public void DeletingASectionLineDeletesItsDrawingsInOneStep()
    {
        Guid line = Line(0, 0, 4, 0, 2, 3, "A");
        Wall(0, 1, 4, 1);
        SectionOf("A", 10, 0);
        SectionOf("A", 20, 0);
        Assert.That(Drawings(), Has.Length.EqualTo(2));
        Select(line);
        Type("_Delete");
        Assert.That(History, Does.Contain("2 drawings"));
        Assert.That(Drawings(), Is.Empty);
        AssertRight();
        Type("_Undo");
        Assert.That((Drawings().Length, Ids(ObjectKind.Section).Length), Is.EqualTo((2, 1)));
    }

    [Test]
    public void ScaleTwoMakesTheLinesTwiceAsLong()
    {
        AddBox(1, 1, 0, 2, 2, 3);
        Guid one = Plan(-1, -1, 5, 5, 10, 0);
        Guid two = Plan(-1, -1, 5, 5, 30, 0, "_Scale 2");
        Assert.That(IsFilled(one, 2.5, 2.5));
        Assert.That(IsFilled(two, 2.5, 2.5), Is.False);
        Assert.That(IsFilled(two, 5, 5));
        Assert.That(Reach(two).Max.X, Is.EqualTo(Reach(one).Max.X * 2).Within(0.01));
        Assert.That(Reach(two).Diagonal.Length, Is.EqualTo(Reach(one).Diagonal.Length * 2).Within(0.01));
    }

    [Test]
    public void ACeilingPlanShowsWhatIsAboveTheCut()
    {
        AddBox(1, 1, 2.5, 2, 2, 3.5);
        Guid floor = Plan(-1, -1, 5, 5, 10, 0);
        Guid ceiling = Plan(-1, -1, 5, 5, 30, 0, "_PlanType");
        Assert.That(HasLine(floor, PartKind.Beyond, 2, 2.5), Is.False);
        Assert.That(HasLine(ceiling, PartKind.Beyond, 2, 2.5), History);
        Assert.That(HasLine(ceiling, PartKind.Beyond, 3, 2.5), "x does not turn over");
    }

    [Test]
    public void AnAreaFromACurveHasOnlyWhatIsInsideIt()
    {
        AddBox(0.2, 0.2, 0, 0.8, 0.8, 3);
        AddBox(3, 2.4, 0, 3.6, 3, 3);
        Guid curve = OnRhino.Get(() => Doc.Objects.AddPolyline([new Rhino.Geometry.Point3d(0, 0, 0), new Rhino.Geometry.Point3d(4, 0, 0),
            new Rhino.Geometry.Point3d(0, 3, 0), new Rhino.Geometry.Point3d(0, 0, 0)]));
        Select(curve);
        Guid drawn = Draw("_-PlanDrawing _FromCurve 12,0");
        Assert.That(IsFilled(drawn, 0.5, 0.5), "inside");
        Assert.That(IsFilled(drawn, 3.3, 2.7), Is.False, "outside");
        Assert.That(Parts(drawn, PartKind.Boundary).OfType<Rhino.Geometry.PolylineCurve>().Single().PointCount, Is.EqualTo(4));
    }

    [Test]
    public void WithoutProjectionASectionShowsOnlyWhatIsCut()
    {
        AddBox(1, -0.5, 0, 2, 0.5, 2);
        AddBox(3, 2, 0, 4, 3, 2);
        Line(0, 0, 5, 0, 2, 4, "A");
        Guid with = SectionOf("A", 12, 0);
        Guid without = Draw("_-SectionDrawing _Options _ShowProjection _Enter A 30,0");
        Assert.That(HasLine(with, PartKind.Beyond, 3, 1), "the box behind");
        Assert.That(Parts(without, PartKind.Beyond), Is.Empty, History);
        Assert.That(IsFilled(without, 1.5, 1));
    }

    [Test]
    public void TheStyleOfASectionDrawingChangesWhatItLooksLike()
    {
        AddBox(1, -0.5, 0, 2, 0.5, 2);
        Line(0, 0, 5, 0, 2, 4, "A");
        InStyles(StylesOf.SectionView, w =>
        {
            w.New();
            w.Type("cut.colour", "#00ff00");
            w.Type("colour", "#0000ff");
            Assert.That(w.Message, Is.Empty);
        });
        Guid drawn = Draw("_-SectionDrawing _Options _Style New_style _Enter A 12,0");
        Assert.That(DrawingSetting(drawn, "drawing_style")!["name"]!.GetValue<string>(), Is.EqualTo("New style"), History);
        Assert.That(PartsOfKind(drawn, PartKind.Cut).Select(p => p.Attributes.ObjectColor).Distinct(), Is.EqualTo(new[] { Color.FromArgb(0, 255, 0) }));
        Assert.That(PartsOfKind(drawn, PartKind.Title).All(p => p.Attributes.ObjectColor == Color.FromArgb(0, 0, 255)));
    }

    [Test]
    public void AllPlanDrawingsOrAllSectionDrawingsCanBeSelected()
    {
        AddBox(1, -0.5, 0, 2, 0.5, 2);
        Line(0, 0, 5, 0, 2, 4, "A");
        Guid plan = Plan(-1, -1, 5, 5, 10, 0);
        Guid section = SectionOf("A", 20, 0);
        Type("_-SelPlanDrawings");
        Assert.That(History, Does.Contain("1 plan drawing selected."));
        Assert.That(OnRhino.Get(() => (Doc.Objects.FindId(plan).IsSelected(false) > 0, Doc.Objects.FindId(section).IsSelected(false) > 0)), Is.EqualTo((true, false)));
        OnRhino.Do(() => Doc.Objects.UnselectAll());
        Type("_-SelSectionDrawings");
        Assert.That(OnRhino.Get(() => (Doc.Objects.FindId(plan).IsSelected(false) > 0, Doc.Objects.FindId(section).IsSelected(false) > 0)), Is.EqualTo((false, true)));
    }

    [Test]
    public void APointOfTheCurveOfAnAreaCanBeMoved()
    {
        AddBox(0.2, 0.2, 0, 0.8, 0.8, 3);
        Guid curve = OnRhino.Get(() => Doc.Objects.AddPolyline([new Rhino.Geometry.Point3d(0, 0, 0), new Rhino.Geometry.Point3d(4, 0, 0),
            new Rhino.Geometry.Point3d(0, 3, 0), new Rhino.Geometry.Point3d(0, 0, 0)]));
        Select(curve);
        Guid drawn = Draw("_-PlanDrawing _FromCurve 12,0");
        double[][] Outline() => System.Text.Json.JsonSerializer.Deserialize<double[][]>(
            System.Text.Json.JsonDocument.Parse(OnRhino.Get(() => Placed(drawn).Record.Text)).RootElement.GetProperty("outline").GetRawText())!;
        Assert.That(Outline()[1], Is.EqualTo(new[] { 4.0, 0.0 }).Within(1e-6));
        Select(drawn);
        OneAction(() => Type("_MoveObjectPoint Point2 18,0"));
        Assert.That(Outline()[1], Is.EqualTo(new[] { 6.0, 0.0 }).Within(1e-6), History);
        Assert.That(Note(drawn), Is.EqualTo("Up to date."));
    }
}
