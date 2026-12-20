using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The font of a tag style, and how its lines lie against each other.</summary>
public sealed class TagTextStyleTests : TagsTest
{
    private Guid Styled(string text, string font, string alignment)
    {
        Wall(0, 0, 6, 0);
        Guid door = Door(3, 0);
        Mark(door, "D3");
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Styles", Edits.AddStyle(
            TagStyleNamed(Starting) with { Name = "Words", Text = text, Frame = "none", Font = font.Length == 0 ? null : font, Alignment = alignment },
            ObjectKind.Tag)));
        return Tag(door, "_Style=Words");
    }

    /// <summary>The boxes of the letters of the upper and the lower line.</summary>
    private static (BoundingBox Upper, BoundingBox Lower) Lines(Guid tag)
    {
        BoundingBox[] boxes = [.. PartsOf(tag, "Text").Select(p => p.GetBoundingBox(true))];
        // Two lines lie one above the other, so the middle of all of them is between them.
        double middle = (boxes.Min(b => b.Min.Y) + boxes.Max(b => b.Max.Y)) / 2;
        BoundingBox Join(IEnumerable<BoundingBox> some) => some.Aggregate(BoundingBox.Empty, (all, b) => { all.Union(b); return all; });
        return (Join(boxes.Where(b => b.Center.Y >= middle)), Join(boxes.Where(b => b.Center.Y < middle)));
    }

    [TestCase("left")]
    [TestCase("right")]
    [TestCase("centre")]
    public void TheLinesLieAtTheirLeftEndsTheirMiddlesOrTheirRightEnds(string alignment)
    {
        Guid tag = Styled("A long first line\\nX", "", alignment);
        Assert.That(Words(tag), Is.EqualTo(new[] { "A long first line", "X" }));
        (BoundingBox upper, BoundingBox lower) = Lines(tag);
        double left = upper.Min.X - lower.Min.X, right = upper.Max.X - lower.Max.X, middle = upper.Center.X - lower.Center.X;
        switch (alignment)
        {
            case "left":
                Assert.That(left, Is.EqualTo(0).Within(1e-4));
                break;
            case "right":
                Assert.That(right, Is.EqualTo(0).Within(1e-4));
                break;
            default:
                Assert.That(middle, Is.EqualTo(0).Within(0.03), "the middles, to within the space a letter keeps at its sides");
                break;
        }
        Assert.That(upper.Diagonal.X, Is.GreaterThan(lower.Diagonal.X * 3), "the lines are as wide as their words");
    }

    [Test]
    public void AFontChangesTheLetters()
    {
        double Width(string font) => Lines(Styled("iiiiiiii", font, "centre")).Upper.Diagonal.X;
        double arial = Width("");
        NewModel(Rhino.UnitSystem.Meters);
        double courier = Width("Courier New");
        Assert.That(courier, Is.GreaterThan(arial * 1.5), "a font where every letter is as wide");
    }

    [Test]
    public void TheStyleWindowHasTheFontAndTheAlignment()
    {
        (_, _, Guid tag) = TaggedDoor();
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(Starting);
            Assert.That(w.Values.Select(v => v.Label), Does.Contain("Font").And.Contain("Alignment of lines"));
            w.Type("font", "Courier New");
            w.Type("alignment", "right");
            Assert.That(draft.Error, Is.Null);
        }));
        TagStyle style = TagStyleNamed(Starting);
        Assert.That((style.Font, style.Alignment), Is.EqualTo(("Courier New", "right")));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3" }));
    }
}
