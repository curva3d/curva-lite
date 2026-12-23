using CurvaLite.Core;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, live sections and drawings show of stairs. A plan cuts at 1.4 m, which is in step 8 of 15.</summary>
public sealed class StairViewTests : StairsTest
{
    /// <summary>How many pixels of a rectangle of the plan differ from the empty view.</summary>
    private static int Drawn(double x1, double y1, double x2, double y2) => OnRhino.Get(() =>
    {
        RhinoView seen = View("Top");
        seen.ActiveViewport.ConstructionGridVisible = seen.ActiveViewport.ConstructionAxesVisible = false;
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(seen.ActiveViewport.Size, DisplayModeDescription.FindByName("Wireframe"));
        Point2d a = seen.ActiveViewport.WorldToClient(new Point3d(x1, y1, 0)), b = seen.ActiveViewport.WorldToClient(new Point3d(x2, y2, 0));
        int empty = picture.GetPixel(3, 3).ToArgb(), count = 0;
        for (int x = (int)Math.Min(a.X, b.X); x <= Math.Max(a.X, b.X); x++)
        {
            for (int y = (int)Math.Min(a.Y, b.Y); y <= Math.Max(a.Y, b.Y); y++)
            {
                count += picture.GetPixel(x, y).ToArgb() == empty ? 0 : 1;
            }
        }
        return count;
    });

    [Test]
    public void AFloorPlanShowsTheLowerStepsAndTheUpperOnesDashed()
    {
        AddLevel(3);
        Guid stair = TwoFlights();
        Show("Top", new BoundingBox(-0.5, -1, 0, 4, 2, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        Assert.That(Drawn((2 * Tread) - 0.03, 0.1, (2 * Tread) + 0.03, 0.4), Is.GreaterThan(10), "the edge of a lower step");
        int dashed = Drawn(2.7, 0.49, 3.4, 0.51), above = Drawn(Corner - 0.4, 0.5 + (2 * Tread) - 0.03, Corner + 0.4, 0.5 + (2 * Tread) + 0.03);
        Assert.That(above, Is.GreaterThan(10), $"the edge of an upper step, {dashed}");
        Assert.That(Drawn(Corner + 0.6, 0.6, 3.9, 1.5), Is.Zero, "beside the stair");
        int numbers = Drawn(1.5 * Tread - 0.05, 0.2, 1.5 * Tread + 0.05, 0.3);
        Edit(Edits.ChangeStyle(StairStyleName, StyleNamed(StairStyleName) with { ShowsNumbers = false }, ObjectKind.Stair));
        Assert.That(Drawn(1.5 * Tread - 0.05, 0.2, 1.5 * Tread + 0.05, 0.3), Is.LessThan(numbers), "the number of the second step");
        OnRhino.Do(() => Doc.Objects.Hide(stair, true));
        Assert.That(Drawn(-0.4, -0.9, 3.9, 1.9), Is.Zero, "nothing of a hidden stair");
    }

    [Test]
    public void AStairAboveTheCutCanBeClicked()
    {
        Guid stair = TwoFlights("_Elevation=1.6");
        Show("Top", new BoundingBox(-0.5, -1, 0, 4, 2, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        RhinoView view = OnRhino.Get(() => View("Top"));
        System.Drawing.Point place = MouseMessages.Pixel(view, new Point3d(1.25, -0.5, 0));
        MouseMessages.Drag(view, place, place);
        Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray()), Is.EqualTo(new[] { stair }));
    }

    [Test]
    public void APlanDrawingShowsBothPartsTheArrowAndTheNumbers()
    {
        Guid stair = TwoFlights();
        // The zero of the drawing is the corner of its area, so everything is 1 m further than in the model.
        Guid plan = Plan(-1, -1, 5, 4, 10, 0);
        for (int step = 1; step <= 7; step++)
        {
            Assert.That(Says(plan, PartKind.Number, $"{step}", 0.35 * Tread, OnStep(step)), $"the number of step {step}");
        }
        Assert.That(Parts(plan, PartKind.Number), Has.Length.EqualTo(7), "and no other");
        Assert.That(Parts(plan, PartKind.Fill), Is.Empty, "a plan does not fill a stair");
        Assert.That(Parts(plan, PartKind.Cut), Is.Empty);
        // The top of step 7 is exactly at the cut.
        for (int step = 1; step <= 6; step++)
        {
            Assert.That(HasLine(plan, PartKind.Beyond, 1 + (step * Tread), 1.3), $"the edge after step {step}");
            Assert.That(HasLine(plan, PartKind.StepsAbove, 1 + (step * Tread), 1.3), Is.False);
        }
        Assert.That(HasLine(plan, PartKind.Beyond, 1 + (6.5 * Tread), 1.5) && HasLine(plan, PartKind.Beyond, 1 + (6.5 * Tread), 0.5), "the sides of step 7");
        Assert.That(HasLine(plan, PartKind.StepsAbove, 1 + (7.5 * Tread), 1.5), "the side of step 8");
        foreach (double y in new[] { 0.5 + Tread, 0.5 + (3 * Tread) })
        {
            Assert.That(HasLine(plan, PartKind.StepsAbove, 1 + Corner - 0.3, 1 + y), "an edge of the second flight");
            Assert.That(HasLine(plan, PartKind.Beyond, 1 + Corner - 0.3, 1 + y), Is.False);
        }
        Assert.That(Parts(plan, PartKind.Symbol), Is.Not.Empty, "the cut line and the arrow");
        Assert.That(OnRhino.Get(() => Placed(plan).Block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == "StepsAbove")
            .Select(p => Doc.Linetypes[p.Attributes.LinetypeIndex].Name).Distinct().Single()), Is.EqualTo("Dashed"));
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        int symbols = Parts(plan, PartKind.Symbol).Length;
        Edit(Edits.ChangeStyle(StairStyleName, StyleNamed(StairStyleName) with { ShowsArrow = false, ShowsNumbers = false }, ObjectKind.Stair));
        Assert.That(Note(plan), Does.Contain("Out of date"));
        Guid quiet = Plan(-1, -1, 5, 4, 10, 10);
        Assert.That(Parts(quiet, PartKind.Number), Is.Empty);
        Assert.That(Parts(quiet, PartKind.Symbol), Is.Not.Empty.And.Length.LessThan(symbols), "only the cut line");
        Assert.That(Exists(stair), Is.True);
    }

    [Test]
    public void ASectionShowsTheStepsAndTheSlabFilled()
    {
        TwoFlights();
        Line(-1, 0, 5, 0, 3, 6, "A");
        Guid drawn = SectionOf("A", 10, 0);
        for (int step = 2; step <= 9; step++)
        {
            double x = 1 + ((step - 0.5) * Tread), top = step * Riser;
            Assert.That((IsFilled(drawn, x, top - 0.05), IsFilled(drawn, x, top + 0.05)), Is.EqualTo((true, false)), $"step {step}");
            Assert.That(HasLine(drawn, PartKind.Cut, x, top), $"the tread of step {step}");
        }
        Assert.That(IsFilled(drawn, 1 + (7.5 * Tread), (7.5 * Riser) - 0.4), Is.False, "under the slab");
        Assert.That(HasLine(drawn, PartKind.Beyond, 1 + Corner, 14 * Riser), "the second flight behind it");
        Section(Ids(ObjectKind.Section).Single(), p => p.Set());
        string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
        foreach (string mode in new[] { "Wireframe", "Shaded", "Technical" })
        {
            Assert.That(IsSeen(view, new Point3d(6.45 * Tread, 0, (7 * Riser) - 0.07), mode), Is.True, "a step, " + mode);
        }
    }

    [Test]
    public void AStairUnderTheCutAndOneOfTheNextLevel()
    {
        AddLevel(3);
        Make($"_-Stair {Calculated} _Height=1 _NumberOfSteps=5 0,0 9,0 _Enter", ObjectKind.Stair);
        Make($"_-Stair {Calculated} _Elevation=3 0,5 9,5 _Enter", ObjectKind.Stair);
        Guid plan = Plan(-1, -1, 5, 7, 10, 0);
        Assert.That(HasLine(plan, PartKind.Beyond, 1 + Tread, 1.3), "the low one is seen from above");
        Assert.That(Parts(plan, PartKind.StepsAbove), Is.Empty);
        Assert.That(Reach(plan).Max.Y, Is.LessThan(2), "nothing of the stair of the next level");
    }
}
