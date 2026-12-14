using CurvaLite.Core;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, sections, elevations, drawings and layouts show of tags.</summary>
public sealed class TagViewTests : TagsTest
{
    private static bool IsHidden(Guid tag, string view) =>
        OnRhino.Get(() => SectionViews.Hides(Doc.Objects.FindId(tag), View(view).ActiveViewport));

    /// <summary>A point on the lower edge of the frame.</summary>
    private static Point3d Edge(Guid tag)
    {
        BoundingBox box = Box(tag);
        return new(box.Center.X, box.Min.Y, box.Center.Z);
    }

    [Test]
    public void AFloorPlanShowsOnlyTheTagsOfObjectsOnItsLevel()
    {
        AddLevel(3);
        Guid lower = TaggedDoor().Tag;
        Guid upper = Tag(Make("_-Wall _Elevation=3 0,5 6,5 _Enter _Enter", ObjectKind.Wall));
        // Where the tag itself lies does not matter.
        SetTag(upper, "position", "3, 3, 0");
        Show("Top", new BoundingBox(1, -2, 0, 5, 4, 3));
        Assert.That(new[] { lower, upper }.Select(t => IsHidden(t, "Top")), Is.All.False, "a view without a cut");
        Select();
        Assert.That(IsSeen("Top", Edge(upper), "Wireframe"));
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That((IsHidden(lower, "Top"), IsHidden(upper, "Top")), Is.EqualTo((false, true)));
        Assert.That(IsSeen("Top", Edge(lower), "Wireframe"));
        Assert.That(IsSeen("Top", Edge(upper), "Wireframe"), Is.False);
    }

    [Test]
    public void SectionsAndElevationsDoNotShowTags()
    {
        (_, Guid door, Guid tag) = TaggedDoor();
        Assert.That((IsHidden(tag, "Front"), IsHidden(tag, "Right"), IsHidden(tag, "Perspective"), IsHidden(tag, "Top")), Is.EqualTo((true, true, false, false)));
        SetTag(tag, "position", "9, 0, 1");
        Select();
        Show("Front", new BoundingBox(8, -1, 0, 10, 1, 2));
        Assert.That(IsSeen("Front", new Point3d(9, 0, 1.004), "Wireframe"), Is.False);
        Activate("Top");
        SetTag(tag, "position", "4, -1, 0");
        Line(3, -2, 3, 5, 7, 0, "A");
        Guid section = SectionOf("A", 20, 0);
        Assert.That(new[] { PartKind.TagFrame, PartKind.TagLabel }.SelectMany(k => Parts(section, k)), Is.Empty);
        Mark(door, "D7");
        Assert.That(Note(section), Is.EqualTo("Up to date."));
    }

    [Test]
    public void APlanDrawingShowsTheTagsOfItsLevel()
    {
        AddLevel(3);
        (_, Guid door, Guid tag) = TaggedDoor();
        Guid upper = Tag(Make("_-Wall _Elevation=3 0,2 6,2 _Enter _Enter", ObjectKind.Wall));
        SetTag(upper, "text", "Up");
        Guid plan = Plan(-1, -2, 8, 5, 20, 0);
        Assert.That(Says(plan, PartKind.TagLabel, "D3", 0.15));
        BoundingBox frame = Parts(plan, PartKind.TagFrame).Single().GetBoundingBox(true);
        Assert.That(frame.Diagonal.Y, Is.EqualTo(Box(tag).Diagonal.Y).Within(1e-6), "as large as in the model");
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        OneAction(() => Mark(door, "D7"));
        Assert.That(Note(plan), Is.Not.EqualTo("Up to date."));
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Says(plan, PartKind.TagLabel, "D7", 0.15));
        Select(tag);
        OneAction(() => Type("_Delete"));
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Parts(plan, PartKind.TagFrame), Is.Empty);
    }

    /// <summary>With annotation scaling, Rhino shows the texts of a model on a layout in their size on paper.</summary>
    [Test]
    public void ATagKeepsItsSizeOnALayout([Values] bool isScaling, [Values] bool isDrawing)
    {
        OnRhino.Do(() => Doc.ModelSpaceAnnotationScalingEnabled = isScaling);
        Edit(Edits.ChangeStyle(Starting, TagStyleNamed(Starting) with { Frame = "rectangle", Text = "I" }, ObjectKind.Tag));
        Guid tag = TaggedDoor().Tag;
        SetTag(tag, "position", "3, -2, 0");
        Point3d at = Box(tag).Center;
        double frame = Box(tag).Diagonal.Y;
        if (isDrawing)
        {
            Guid plan = Plan(-1, -3, 8, 5, 20, 0);
            BoundingBox drawn = Parts(plan, PartKind.TagFrame).Single().GetBoundingBox(true);
            at = OnRhino.Get(() => Placed(plan).Block.InstanceXform * drawn.Center);
        }
        // At 1:10 a metre is 100 mm, and an inch has 150 pixels.
        const double pixels = 100 * 150 / 25.4;
        using System.Drawing.Bitmap paper = Paper(at, 10, 150);
        int half = (int)(frame * pixels / 2) + 20;
        double[] column = [.. Enumerable.Range(-half, 2 * half).Select(i => (double)paper.GetPixel(paper.Width / 2, (paper.Height / 2) + i).GetBrightness())];
        double light = column.Max();
        int[] dark = [.. Enumerable.Range(0, 2 * half).Where(i => column[i] < light - 0.3).Select(i => i - half)];
        Assert.That(dark, Is.Not.Empty);
        Assert.That(dark[^1] - dark[0], Is.EqualTo(frame * pixels).Within(5), "the frame");
        int[] letter = [.. dark.Where(i => Math.Abs(i) < (frame * pixels / 2) - 8)];
        Assert.That(letter[^1] - letter[0], Is.EqualTo(0.15 * pixels).Within(5), "the letter");
    }
}
