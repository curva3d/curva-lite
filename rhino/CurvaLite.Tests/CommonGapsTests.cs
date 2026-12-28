using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Drawings;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What every kind of object shares: the styles window with its tool buttons and picture, guides, annotation styles and drawings.</summary>
public sealed class CommonGapsTests : GuidesTest
{
    private static StylesWindow WindowOf(ObjectKind kind, StyleDraft draft) => kind switch
    {
        ObjectKind.Column => new ProfilesDialog(Doc, draft),
        ObjectKind.Stair => new StairsDialog(Doc, draft),
        ObjectKind.Railing => new RailingsDialog(Doc, draft),
        ObjectKind.CurtainWall => new CurtainWallsDialog(Doc, draft),
        ObjectKind.Door => new DoorsDialog(Doc, draft),
        ObjectKind.Window => new WindowsDialog(Doc, draft),
        ObjectKind.Guide => new GuidesDialog(Doc, draft),
        ObjectKind.Space => new SpacesDialog(Doc, draft),
        ObjectKind.Tag => new TagsDialog(Doc, draft),
        ObjectKind.Table => new TablesDialog(Doc, draft),
        _ => new StylesDialog(Doc, draft),
    };

    /// <summary>The buttons and the list in the order that they are in the window.</summary>
    private static IEnumerable<Control> Inside(Control control) =>
        new[] { control }.Concat(control is Container container ? container.Children.SelectMany(Inside) : []);

    [Test]
    public void TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle()
    {
        ObjectKind[] kinds = [ObjectKind.Wall, ObjectKind.Slab, ObjectKind.Roof, ObjectKind.Column, ObjectKind.Stair, ObjectKind.Railing,
            ObjectKind.CurtainWall, ObjectKind.Space, ObjectKind.Tag, ObjectKind.Door, ObjectKind.Window, ObjectKind.Guide];
        foreach (ObjectKind kind in kinds)
        {
            InWindow(kind, draft => WindowOf(kind, draft), (w, _) =>
            {
                Control[] all = [.. Inside(w.Content)];
                string[] names = ["Duplicate", "Rename", "Delete"];
                int[] at = [.. names.Select(n => Array.FindIndex(all, c => c is Button { Text: var t } && t == n))];
                int list = Array.FindIndex(all, c => c is ListBox);
                Assert.That(at, Has.All.GreaterThanOrEqualTo(0), kind.Words());
                Assert.That(at, Has.All.LessThan(list), $"{kind.Words()}: the buttons are above the list");
                Assert.That(w.Picture.Message, Is.Empty, kind.Words());
                Assert.That(w.Picture.Drawn.Sum(d => d.Lines.Length), Is.GreaterThan(0), kind.Words());
            });
        }
    }

    [Test]
    public void ThePictureOfAStyleFollowsTheStyleThatIsChosen()
    {
        InWindow(ObjectKind.Wall, draft => WindowOf(ObjectKind.Wall, draft), (w, _) =>
        {
            int first = w.Picture.Times;
            w.Duplicate();
            Assert.That(w.Picture.Times, Is.GreaterThan(first));
        });
        foreach (ObjectKind kind in new[] { ObjectKind.Wall, ObjectKind.Slab, ObjectKind.Stair, ObjectKind.Door, ObjectKind.Window, ObjectKind.Table })
        {
            InWindow(kind, draft => WindowOf(kind, draft), (w, _) =>
            {
                w.Duplicate();
                Assert.That(w.Picture.Message, Is.Empty, $"{kind.Words()}: a style that is not saved yet");
                Assert.That(w.Picture.Drawn.Sum(d => d.Lines.Length), Is.GreaterThan(0), kind.Words());
            });
        }
    }

    [Test]
    public void AGuideHoldsFurnitureUnlessItsStyleLetsItGo()
    {
        OnRhino.Do(() => Doc.InstanceDefinitions.Add("Chair", "", Point3d.Origin,
            [new Box(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5), new Interval(0, 0.9)).ToBrep()]));
        Guid guide = Guide(0, -1, 0, 7);
        Make("_-Furniture Chair 0,3 _Enter _Enter", ObjectKind.Furniture);
        Guid chair = Ids(ObjectKind.Furniture)[0];
        MoveWithRhino([guide], 2);
        AssertBox(chair, new(2, 3, 0), new(2.5, 3.5, 0.9));
        GuideStyle start = OnRhino.Get(() => (GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).Single());
        Edit(Edits.AddStyle(start with { Name = "No furniture", Holds = start.Holds with { Furniture = false } }, ObjectKind.Guide));
        PanelTests.Change(ObjectKind.Guide, [guide], "style", "No furniture");
        MoveWithRhino([guide], 2);
        AssertBox(chair, new(2, 3, 0), new(2.5, 3.5, 0.9));
    }

    [Test]
    public void TheWindowOfGuideStylesHasASwitchForFurnitureElementsAndAnnotations()
    {
        InWindow(ObjectKind.Guide, draft => new GuidesDialog(Doc, draft), (w, _) =>
        {
            w.Type("furniture", "No");
            w.Type("elements", "No");
            w.Type("annotations", "No");
            Assert.That(w.Message, Is.Empty);
        });
        GuideStyle style = OnRhino.Get(() => (GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).First());
        Assert.That((style.Holds.Furniture, style.Holds.Elements, style.Holds.Annotations), Is.EqualTo((false, false, false)));
    }

    [Test]
    public void ATagTakesTheFontAndTheHeightOfARhinoAnnotationStyle()
    {
        OnRhino.Do(() => Doc.DimStyles.Add(new DimensionStyle { Name = "Notes", TextHeight = 0.45 * Units.Of(Doc).Scale }, false));
        double Height(string? style)
        {
            DrawnTag tag = new([new SectionText("A", [0, 0], 0.15, false)], "none", 0.15, AnnotationStyle: style);
            return OnRhino.Get(() => TagShape.Make(Doc, tag, Units.Of(Doc).Scale).Letters
                .Select(l => l.GetBoundingBox(true)).Aggregate(BoundingBox.Empty, BoundingBox.Union).Diagonal.Y);
        }
        Assert.That(Height("Notes") / Height(null), Is.EqualTo(3).Within(0.05));
        Assert.That(Height("Not there"), Is.EqualTo(Height(null)).Within(1e-9), "a style that the file lacks changes nothing");
        InWindow(ObjectKind.Tag, draft => new TagsDialog(Doc, draft), (w, _) =>
        {
            w.Type("annotation_style", "Notes");
            Assert.That(w.Message, Is.Empty);
        });
        Assert.That(OnRhino.Get(() => ((TagStyle)StyleStore.AllOf(Doc, ObjectKind.Tag).First()).AnnotationStyle), Is.EqualTo("Notes"));
    }

    [Test]
    public void ATableStyleHasTheSameChoiceOfAnAnnotationStyle()
    {
        OnRhino.Do(() => Doc.DimStyles.Add(new DimensionStyle { Name = "Notes", TextHeight = 0.0025 * Units.Of(Doc).Scale }, false));
        InWindow(ObjectKind.Table, draft => new TablesDialog(Doc, draft), (w, _) =>
        {
            w.Type("annotation_style", "Notes");
            Assert.That(w.Message, Is.Empty);
        });
        Assert.That(OnRhino.Get(() => ((TableStyle)StyleStore.AllOf(Doc, ObjectKind.Table).First()).AnnotationStyle), Is.EqualTo("Notes"));
    }

    [Test]
    public void ATableStyleHasOneTickToShowOrHideItsTotalRow()
    {
        Assert.That(OnRhino.Get(() => ((TableStyle)StyleStore.AllOf(Doc, ObjectKind.Table).First()).ShowTotal), Is.True, "shown at the start");
        InWindow(ObjectKind.Table, draft => new TablesDialog(Doc, draft), (w, _) =>
        {
            w.Type("show_total", "No");
            Assert.That(w.Message, Is.Empty);
        });
        Assert.That(OnRhino.Get(() => ((TableStyle)StyleStore.AllOf(Doc, ObjectKind.Table).First()).ShowTotal), Is.False);
    }


    [Test]
    public void SpaceAndGuideStylesHaveTheSameChoiceOfAnAnnotationStyle()
    {
        OnRhino.Do(() => Doc.DimStyles.Add(new DimensionStyle { Name = "Notes", TextHeight = 0.0025 * Units.Of(Doc).Scale }, false));
        InWindow(ObjectKind.Space, draft => new SpacesDialog(Doc, draft), (w, _) =>
        {
            w.Type("annotation_style", "Notes");
            Assert.That(w.Message, Is.Empty);
        });
        InWindow(ObjectKind.Guide, draft => new GuidesDialog(Doc, draft), (w, _) =>
        {
            w.Type("annotation_style", "Notes");
            Assert.That(w.Message, Is.Empty);
        });
        Assert.That(OnRhino.Get(() => ((SpaceStyle)StyleStore.AllOf(Doc, ObjectKind.Space).First()).AnnotationStyle), Is.EqualTo("Notes"));
        Assert.That(OnRhino.Get(() => ((GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).First()).AnnotationStyle), Is.EqualTo("Notes"));
    }

    private static double Z(Guid id) => OnRhino.Get(() => (((InstanceObject)Doc.Objects.FindId(id)).InstanceXform * Point3d.Origin).Z);

    [Test]
    public void TheElevationOfADrawingIsTypedInItsPanelAndUndoneInOneStep()
    {
        Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 3, 20, 0);
        double before = Z(plan);
        double scale = OnRhino.Get(() => Units.Of(Doc).Scale);
        DrawingsTest.Set(plan, "elevation", "2");
        Assert.That(Z(plan), Is.EqualTo(2 * scale).Within(1e-6));
        Type("_Undo");
        Assert.That(Z(plan), Is.EqualTo(before).Within(1e-6));
        AssertRight();
    }

    [Test]
    public void TheTolerancesOfADrawingAreTypedAndEmptyMeansThoseOfTheFile()
    {
        Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 3, 20, 0);
        double scale = OnRhino.Get(() => Units.Of(Doc).Scale);
        JsonObject Settings() => OnRhino.Get(() => PlacedDrawing.Find(Doc, plan)!.Record.Settings());
        Assert.That(Settings()["tolerance"], Is.Null);
        DrawingsTest.Set(plan, "tolerance", $"{0.005 * scale}");
        DrawingsTest.Set(plan, "angle_tolerance", "3");
        Assert.That(Settings()["tolerance"]!.GetValue<double>(), Is.EqualTo(0.005).Within(1e-9));
        Assert.That(Settings()["angle_tolerance"]!.GetValue<double>(), Is.EqualTo(3).Within(1e-9));
        DrawingsTest.Set(plan, "tolerance", "");
        DrawingsTest.Set(plan, "angle_tolerance", "");
        Assert.That(Settings()["tolerance"], Is.Null);
        Assert.That(Settings()["angle_tolerance"], Is.Null);
        AssertRight();
    }
}
