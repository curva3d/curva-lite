using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Section styles where things are cut, as docs/behaviour/27 and 31 say.</summary>
public sealed class CutHatchTests : SpacesTest
{
    private static readonly System.Drawing.Color Red = System.Drawing.Color.FromArgb(255, 0, 0), Blue = System.Drawing.Color.FromArgb(0, 0, 255);

    /// <summary>Give an object a section style of its own, as Rhino's page in the Properties panel does.</summary>
    private static void Hatched(Guid id, string pattern, System.Drawing.Color? lines = null, System.Drawing.Color? back = null, double scale = 1, double turn = 0, bool outline = true) =>
        OnRhino.Do(() =>
        {
            using SectionStyle style = new()
            {
                HatchIndex = SpaceShape.Pattern(Doc, pattern)?.Index ?? -1,
                HatchScale = scale,
                HatchRotationRadians = turn,
                HatchPatternColor = lines ?? System.Drawing.Color.Empty,
                BackgroundFillMode = back is null ? SectionBackgroundFillMode.None : SectionBackgroundFillMode.SolidColor,
                BackgroundFillColor = back ?? System.Drawing.Color.Empty,
                BoundaryVisible = outline,
            };
            ObjectAttributes look = Doc.Objects.FindId(id).Attributes.Duplicate();
            look.SectionAttributesSource = ObjectSectionAttributesSource.FromObject;
            look.SetCustomSectionStyle(style);
            Doc.Objects.ModifyAttributes(id, look, true);
        });

    /// <summary>The height of the cut of a floor plan, from its first level.</summary>
    private static readonly Limit InPlan = new(new Point3d(0, 0, 1.4), -Vector3d.ZAxis, false);

    /// <summary>The middles of lines, in an order that does not depend on how they were made.</summary>
    private static Point3d[] Starts(IEnumerable<GeometryBase> lines) => [.. lines.OfType<Curve>().Select(c => c.PointAt(c.Domain.Mid)).OrderBy(p => p.X).ThenBy(p => p.Y)];

    [Test]
    public void AHatchLiesTheSameInTheViewAndInThePlanDrawing()
    {
        Guid wall = Wall(0, 0, 4, 0);
        // No line of it lies exactly on an edge of the wall, where it would be a matter of rounding.
        Hatched(wall, "Hatch1", Red, scale: 0.11, turn: 0.3);
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        Point3d[] drawn = Starts(Parts(plan, PartKind.Hatch));
        Point3d[] seen = OnRhino.Get(() => Starts(CutFaces.Of([Doc.Objects.FindId(wall)], InPlan).Single().Face.Parts.SelectMany(p => p.Hatch(p.Look!))));
        Assert.That(seen, Has.Length.GreaterThan(5));
        Assert.That(drawn, Has.Length.EqualTo(seen.Length), $"in the drawing {string.Join("; ", drawn)}\nin the view {string.Join("; ", seen)}");
        // The drawing starts at the corner of its area.
        Assert.That(drawn.Zip(seen, (d, s) => new Point2d(d.X, d.Y).DistanceTo(new Point2d(s.X + 1, s.Y + 1))).Max(), Is.LessThan(0.002));
        Assert.That(Parts(plan, PartKind.Fill), Is.Empty, "no fill behind it");
    }

    [Test]
    public void EachLayerHasItsOwnHatchInASection()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Guid slab = Slab(0, -2, 4, 2);
        string[] patterns = ["Hatch1", "Grid", "Hatch2", "Solid"];
        InWindow(ObjectKind.Wall, draft => new StylesDialog(Doc, draft), (window, _) =>
        {
            window.Select("Outside wall 350 mm");
            for (int i = 0; i < patterns.Length; i++)
            {
                window.Looks.Choose(StyleLooks.LayerPart(i));
                window.Looks.Type("section_style", "own");
                window.Looks.Type("pattern", patterns[i]);
                window.Looks.Type("pattern_scale", "0.05");
                Assert.That(window.Message, Is.Empty);
            }
        });
        Hatched(slab, "Plus", scale: 0.05);
        Limit limit = new(new Point3d(2, 0, 0), Vector3d.XAxis, false);
        string[] found = OnRhino.Get(() => CutFaces.Of([Doc.Objects.FindId(wall), Doc.Objects.FindId(slab)], limit)
            .SelectMany(f => f.Face.Parts).Select(p => p.Look?.Key(Doc).Split(' ')[0] ?? "none").ToArray());
        Assert.That(found, Is.EquivalentTo(patterns.Append("Plus")));
        Line(2, -3, 2, 3, 5, 0, "A");
        Guid drawing = SectionOf("A", 10, 0);
        Assert.That(Parts(drawing, PartKind.Hatch).Length, Is.GreaterThan(20));
        Assert.That(Parts(drawing, PartKind.Fill), Has.Length.EqualTo(1), "the layer with a solid hatch");
        Assert.That(Parts(drawing, PartKind.Layer).Length, Is.GreaterThanOrEqualTo(3), "the lines between the layers stay");
    }

    [Test]
    public void EachLayerOfASlabHasItsOwnHatchInASection()
    {
        Guid slab = Slab(0, -2, 4, 2);
        InWindow(ObjectKind.Slab, draft => new StylesDialog(Doc, draft), (window, _) =>
        {
            window.Select(Floor);
            foreach ((int layer, string pattern) in new[] { (0, "Grid"), (1, "Solid") })
            {
                window.Looks.Choose(StyleLooks.LayerPart(layer));
                window.Looks.Type("section_style", "own");
                window.Looks.Type("pattern", pattern);
                Assert.That(window.Message, Is.Empty);
            }
        });
        Limit limit = new(new Point3d(2, 0, 0), Vector3d.XAxis, false);
        string[] found = OnRhino.Get(() => CutFaces.Of([Doc.Objects.FindId(slab)], limit)
            .SelectMany(f => f.Face.Parts).Select(p => p.Look?.Key(Doc).Split(' ')[0] ?? "none").ToArray());
        Assert.That(found, Does.Contain("Grid").And.Contain("Solid"));
        Line(2, -3, 2, 3, 5, 0, "A");
        Guid drawing = SectionOf("A", 10, 0);
        Assert.That(Parts(drawing, PartKind.Hatch).Length, Is.GreaterThan(5), "the layer with a grid");
        Assert.That(Parts(drawing, PartKind.Fill), Is.Not.Empty, "the layer with a solid hatch");
    }

    /// <summary>With the same hatch the line between a wall and a column goes. The colour does not count.</summary>
    [TestCase("Hatch1", 0.1, 0, false)]
    [TestCase("Grid", 0.1, 0, true)]
    [TestCase("Hatch1", 0.2, 0, true)]
    [TestCase("Hatch1", 0.1, 0.5, true)]
    public void NoLineIsBetweenEqualHatches(string pattern, double scale, double turn, bool hasLine)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid column = Make("_-Column 2,0 _Enter _Enter", ObjectKind.Column);
        Hatched(wall, "Hatch1", Red, scale: 0.1);
        Hatched(column, pattern, Blue, scale: scale, turn: turn);
        BoundingBox box = Box(column);
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        // The side of the column in the middle of the wall.
        Assert.That(HasLine(plan, PartKind.Cut, box.Max.X + 1, 1.013), Is.EqualTo(hasLine));
        Assert.That(HasLine(plan, PartKind.Cut, 1, 1.013), "the end of the wall stays");
    }

    [Test]
    public void AHatchShowsInAFloorPlan()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Hatched(wall, "Solid", Red);
        Show("Top", new BoundingBox(-1, -1, 0, 5, 1, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        System.Drawing.Color seen = Colour("Top", new Point3d(1.3, 0.03, 1.4), "Shaded");
        Assert.That((seen.R > 200, seen.G < 60, seen.B < 60), Is.EqualTo((true, true, true)), $"{seen}");
        Hatched(wall, "", back: Blue);
        seen = Colour("Top", new Point3d(1.3, 0.03, 1.4), "Shaded");
        Assert.That((seen.R < 60, seen.B > 200), Is.EqualTo((true, true)), $"{seen}");
    }

    [Test]
    public void AHatchOfALayerCountsAndAnotherOneMakesADrawingOutOfDate()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        Assert.That(Parts(plan, PartKind.Hatch), Is.Empty);
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        OnRhino.Do(() =>
        {
            Layer layer = Doc.Layers[Doc.Objects.FindId(wall).Attributes.LayerIndex];
            using SectionStyle style = new() { HatchIndex = SpaceShape.Pattern(Doc, "Grid")!.Value.Index, HatchScale = 0.1 };
            layer.SetCustomSectionStyle(style);
            Doc.Layers.Modify(layer, layer.Index, true);
            Assert.That(Doc.Layers[layer.Index].GetCustomSectionStyle(), Is.Not.Null);
        });
        Assert.That(OnRhino.Get(() => CutFaces.Of([Doc.Objects.FindId(wall)], InPlan).Single().Face.Parts.Single().Look!.Key(Doc)), Does.StartWith("Grid"));
        Assert.That(Note(plan), Is.Not.EqualTo("Up to date."));
    }

    [Test]
    public void AnOutlineCanBeLeftOut()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Hatched(wall, "Hatch1", scale: 0.1, outline: false);
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        Assert.That(Parts(plan, PartKind.Cut), Is.Empty);
        Assert.That(Parts(plan, PartKind.Hatch), Is.Not.Empty);
    }
}
