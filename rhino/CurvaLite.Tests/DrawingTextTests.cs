using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Texts in drawings have the size that belongs to the drawing, wherever they are shown.</summary>
public sealed class DrawingTextTests : StairsTest
{
    private const double TitleHeight = 0.25, NumberHeight = 0.35 * Tread;

    /// <summary>The number of the second step, seen from the start of the stair.</summary>
    private static readonly BoundingBox SecondNumber = new(Tread + 0.03, 0.05, 0, (2 * Tread) - 0.03, 0.45, 0);

    /// <summary>How high the dark part of a place of the model is on paper, in mm. The paper has a point of it in its middle.</summary>
    private static double Height(System.Drawing.Bitmap paper, Point3d centre, double scale, BoundingBox place)
    {
        double dot = paper.Width / 297.0;
        int X(double x) => (int)((148.5 + ((x - centre.X) * 1000 / scale)) * dot);
        int Y(double y) => (int)((105 - ((y - centre.Y) * 1000 / scale)) * dot);
        int[] rows = [.. Enumerable.Range(Y(place.Max.Y), Y(place.Min.Y) - Y(place.Max.Y))
            .Where(y => Enumerable.Range(X(place.Min.X), X(place.Max.X) - X(place.Min.X)).Any(x => paper.GetPixel(x, y).GetBrightness() < 0.4))];
        return rows.Length == 0 ? 0 : (rows[^1] - rows[0] + 1) / dot;
    }

    private static BoundingBox Moved(BoundingBox box, double x, double y) => new(box.Min + new Vector3d(x, y, 0), box.Max + new Vector3d(x, y, 0));

    private static bool SetScaling(bool isOn) => OnRhino.Get(() => Doc.LayoutSpaceAnnotationScalingEnabled = isOn);

    [TestCase(50, true)]
    [TestCase(50, false)]
    [TestCase(100, true)]
    [TestCase(100, false)]
    public void TextsHaveTheirOwnSizeOnPaper(double scale, bool isScaled)
    {
        OneFlight();
        Line(-1, 0, 5, 0, 3, 6, "A");
        Plan(-1, -1, 5, 2, 10, 0);
        SectionOf("A", 10, 5);
        SetScaling(isScaled);
        Point3d centre = new(13, 3, 0);
        using System.Drawing.Bitmap paper = Paper(centre, scale, 600);
        double number = Height(paper, centre, scale, Moved(SecondNumber, 11, 1));
        double plan = Height(paper, centre, scale, new BoundingBox(10, -0.65, 0, 10.2, -0.1, 0));
        // The title starts under the left end of what is drawn, 1 m from where the drawing begins.
        double section = Height(paper, centre, scale, new BoundingBox(10.9, 4.35, 0, 11.3, 4.9, 0));
        TestContext.Out.WriteLine($"1:{scale}, scaling {isScaled}: number {number:0.00} mm, titles {plan:0.00} and {section:0.00} mm");
        Assert.That(number, Is.EqualTo(NumberHeight * 1000 / scale).Within(0.15), "the number of a step");
        Assert.That(new[] { plan, section }, Is.All.EqualTo(TitleHeight * 1000 / scale).Within(0.15), "the titles");
        Assert.That(OnRhino.Get(() => Doc.LayoutSpaceAnnotationScalingEnabled), Is.EqualTo(isScaled), "the setting of the document");
    }

    [TestCase(50, true)]
    [TestCase(50, false)]
    [TestCase(100, true)]
    [TestCase(100, false)]
    public void NamesOfSectionLinesHaveTheirOwnSizeOnPaper(double scale, bool isScaled)
    {
        Line(-1, 0, 5, 0, 3, 6, "H");
        SetScaling(isScaled);
        Point3d centre = new(2, 0, 0);
        using System.Drawing.Bitmap paper = Paper(centre, scale, 600);
        double[] names = [.. new[] { -1.0, 5 }.Select(x => Height(paper, centre, scale, new BoundingBox(x - 0.2, -0.6, 0, x + 0.2, -0.05, 0)))];
        TestContext.Out.WriteLine($"1:{scale}, scaling {isScaled}: names {names[0]:0.00} and {names[1]:0.00} mm");
        Assert.That(names, Is.All.EqualTo(0.25 * 1000 / scale).Within(0.15));
    }

    /// <summary>An older version made the name as a text.</summary>
    [Test]
    public void AnOldSectionLineGetsLettersWhenItChanges()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        MakeOld(id);
        Select(id);
        Type("_MoveObjectPoint _SectionEnd 5,0");
        AssertRight();
        Assert.That(ShowsAtBothEnds(PartsOf(id), "S1", 0.25));
        Type("_Undo");
        Assert.That(PartsOf(id).OfType<TextEntity>().Count(), Is.EqualTo(2), "one step back");
    }

    [Test]
    public void AnOldFileGetsLettersWhenItIsOpened()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        MakeOld(id);
        string file = File("old-section.3dm");
        OnRhino.Do(() => Assert.That(Doc.WriteFile(file, new Rhino.FileIO.FileWriteOptions()), Is.True));
        Open(file);
        AssertRight();
        Assert.That(ShowsAtBothEnds(PartsOf(id), "S1", 0.25));
    }

    private static void MakeOld(Guid id)
    {
        OnRhino.Do(() =>
        {
            InstanceDefinition made = ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition;
            List<(GeometryBase, ObjectAttributes)> old = [.. made.GetObjects().Where(p => p.Geometry is Curve).Select(p => (p.Geometry.Duplicate(), p.Attributes.Duplicate()))];
            old.AddRange(new[] { 0.0, 4 }.Select(x => ((GeometryBase)LevelText.Make("S1", new Plane(new Point3d(x, -0.3, 0), Vector3d.ZAxis), 0.25),
                made.GetObjects()[0].Attributes.Duplicate())));
            Doc.InstanceDefinitions.ModifyGeometry(made.Index, old.Select(o => o.Item1), old.Select(o => o.Item2));
            Doc.InstanceDefinitions.Modify(made.Index, "Curva Lite Section 0123456789ABCDEF", "", true);
        });
        Assert.That(PartsOf(id).OfType<TextEntity>().Count(), Is.EqualTo(2));
    }

    [TestCase(50, true)]
    [TestCase(50, false)]
    [TestCase(100, true)]
    [TestCase(100, false)]
    public void StepNumbersOfALivePlanHaveTheirOwnSizeOnPaper(double scale, bool isScaled)
    {
        OneFlight();
        SetScaling(isScaled);
        Guid level = GroundFloor;
        using System.Drawing.Bitmap paper = Paper(Point3d.Origin, scale, 600, v => LevelViews.SetCut(v, level));
        double number = Height(paper, Point3d.Origin, scale, SecondNumber);
        TestContext.Out.WriteLine($"1:{scale}, scaling {isScaled}: number {number:0.00} mm");
        Assert.That(number, Is.EqualTo(NumberHeight * 1000 / scale).Within(0.15));
    }

    [TestCase("Façade détaillée – São João, ÅÄÖ ñ ü")]
    [TestCase("Ground floor 1:100")]
    [TestCase("%&@ 8 i j é “quoted”")]
    public void ATitleSaysWhatWasTyped(string title)
    {
        AddBox(1, 1, 0, 2, 2, 2);
        Guid plan = Plan(0, 0, 4, 3, 12, 0);
        OneAction(() => DrawingsTest.Set(plan, "title", title));
        Assert.That(Says(plan, PartKind.Title, title, TitleHeight));
        Assert.That(Parts(plan, PartKind.Title).SelectMany(p => ((Hatch)p).Get3dCurves(false)), Is.Not.Empty, "the holes in letters stay open");
    }

    /// <summary>Arial has no such letters, so Rhino takes them from another font.</summary>
    [Test]
    public void ATitleInAnotherScriptIsNotLost()
    {
        AddBox(1, 1, 0, 2, 2, 2);
        Guid plan = Plan(0, 0, 4, 3, 12, 0);
        OneAction(() => DrawingsTest.Set(plan, "title", "平面図"));
        Assert.That(Parts(plan, PartKind.Title), Is.Not.Empty);
    }

    /// <summary>A template can enlarge all texts and have another font, and a file can be in another unit.</summary>
    [Test]
    public void TheTextStyleOfTheFileChangesNothing()
    {
        NewModel(Rhino.UnitSystem.Millimeters);
        OnRhino.Do(() =>
        {
            DimensionStyle style = Doc.DimStyles.Current;
            (style.DimensionScale, style.TextHeight, style.Font) = (100, 7, new Font("Times New Roman"));
            Doc.DimStyles.Modify(style, style.Index, true);
        });
        AddBox(1000, 1000, 0, 2000, 2000, 2000);
        Guid plan = Plan(0, 0, 4000, 3000, 12000, 0);
        OneAction(() => DrawingsTest.Set(plan, "title", "HTE"));
        BoundingBox[] letters = [.. Parts(plan, PartKind.Title).Select(p => p.GetBoundingBox(true))];
        Assert.That(letters, Has.Length.EqualTo(3));
        Assert.That(letters.Select(l => l.Diagonal.Y), Is.All.EqualTo(250).Within(3));
        Assert.That(letters.Select(l => l.Max.Y), Is.All.EqualTo(-250).Within(3), "under the area");
    }

    [TestCase(true, TestName = "UpdatingAnOldDrawingReplacesItsTitle")]
    [TestCase(false, TestName = "RenamingAnOldDrawingReplacesItsTitle")]
    public void Old(bool isUpdated)
    {
        TwoFlights();
        Guid plan = Plan(-1, -1, 5, 4, 10, 0);
        // Until now the title and the numbers were texts.
        OnRhino.Do(() =>
        {
            InstanceDefinition made = Placed(plan).Block.InstanceDefinition;
            RhinoObject[] parts = made.GetObjects();
            List<(GeometryBase, ObjectAttributes)> old = [.. parts.Where(p => p.Attributes.Name is not ("Title" or "Number"))
                .Select(p => (p.Geometry.Duplicate(), p.Attributes.Duplicate()))];
            ObjectAttributes Of(string kind) => parts.First(p => p.Attributes.Name == kind).Attributes.Duplicate();
            Plane At(double x, double y) => new(new Point3d(x, y, 0), Vector3d.ZAxis);
            old.Add((LevelText.Make("Floor 1", At(0, -0.25), TitleHeight, TextJustification.TopLeft), Of("Title")));
            for (int step = 1; step <= 7; step++)
            {
                old.Add((LevelText.Make($"{step}", At(OnStep(step).Center.X, OnStep(step).Center.Y), NumberHeight), Of("Number")));
            }
            Doc.InstanceDefinitions.ModifyGeometry(made.Index, old.Select(o => o.Item1), old.Select(o => o.Item2));
        });
        Assert.That(Parts(plan, PartKind.Title).Single(), Is.InstanceOf<TextEntity>());
        Select(plan);
        OneAction(() =>
        {
            if (isUpdated)
            {
                Type("_UpdateDrawings");
            }
            else
            {
                DrawingsTest.Set(plan, "title", "Ground floor");
            }
        });
        Assert.That(Says(plan, PartKind.Title, isUpdated ? "Floor 1" : "Ground floor", TitleHeight), "one title");
        Assert.That(OnRhino.Get(() => Placed(plan).Block.InstanceDefinition.GetObjects().Count(p => p.Geometry is TextEntity)), Is.Zero);
        for (int step = 1; step <= 7; step++)
        {
            Assert.That(Says(plan, PartKind.Number, $"{step}", NumberHeight, OnStep(step)), $"the number of step {step}");
        }
    }
}
