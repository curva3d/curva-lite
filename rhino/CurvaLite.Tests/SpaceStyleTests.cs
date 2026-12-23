using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The space styles, their window, and the text of labels.</summary>
public sealed class SpaceStyleTests : SpacesTest
{
    [Test]
    public void AFileStartsWithTwoStyles()
    {
        Assert.That(StyleNames(ObjectKind.Space), Is.EqualTo(new[] { Start, Room, Lined }));
        Type("_-SpaceStyles");
        Assert.That(History, Does.Contain("%<area>%"));
    }

    [Test]
    public void EveryValueOfAStyleCanBeChangedInItsWindow()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        SpaceStyle expected = new(Room, new SpaceHatch("Grid", 0.05, 45, "#102030"), false, true, "A\\n%<area>%", 0.3, true, false);
        OneAction(() => InWindow((w, draft) =>
        {
            Assert.That(w.Title, Is.EqualTo("Space styles"));
            w.Select(Room);
            foreach ((string key, string typed) in new[]
            {
                ("pattern", "Grid"), ("hatch_scale", "0.05"), ("hatch_rotation", "45"), ("own_colour", "No"), ("own_colour", "Yes"), ("colour", "#102030"),
                ("outline_in_plan", "No"), ("outline_elsewhere", "Yes"), ("text", "A\\n%<area>%"), ("text_height", "30 cm"), ("border", "Yes"),
                ("hatch_below_label", "No"),
            })
            {
                string before = Edits.Json(w.Chosen!).ToJsonString();
                w.Type(key, typed);
                Assert.That(draft.Error, Is.Null, key);
                Assert.That(Edits.Json(w.Chosen!).ToJsonString(), Is.Not.EqualTo(before), key);
            }
        }));
        Assert.That(StyleNamed(Room), Is.EqualTo(expected));
        Assert.That(Label(space), Is.EqualTo(new[] { "A", "21.09" }));
        Curve[] lines = [.. PartsOf(space, "Hatch").Cast<Curve>()];
        Assert.That(lines.Select(l => l.PointAtEnd - l.PointAtStart).Select(v => Math.Abs(v.X) - Math.Abs(v.Y)), Is.All.EqualTo(0).Within(1e-6), "turned by 45 degrees");
        BoundingBox border = PartsOf(space, "Border").Single().GetBoundingBox(true);
        double[] apart = OnRhino.Get(() => Doc.HatchPatterns.FindName("Grid").HatchLines.Select(l => Math.Abs(l.Offset.Y)).ToArray());
        Assert.That(apart, Has.Length.EqualTo(2), "lines in two directions");
        Assert.That(lines.Sum(l => l.GetLength()) * 0.05 / apart.Sum(a => 1 / a), Is.EqualTo(SixByFour - (border.Diagonal.X * border.Diagonal.Y)).Within(0.05), "the scale");
        Assert.That(lines.Any(l => border.Contains(l.PointAtNormalizedLength(0.5), true)), Is.False, "no hatch below the label");
        ObjectAttributes look = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(space)).InstanceDefinition.GetObjects().First(p => p.Attributes.Name == "Hatch").Attributes);
        Assert.That(look.ObjectColor.ToArgb() & 0xffffff, Is.EqualTo(0x102030));
    }

    /// <summary>With hatch scaling, Rhino shows the pattern of a hatch on a layout in its size on paper.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void APatternHasTheSameLinesWithHatchScalingOnPaper(bool isScaling)
    {
        OnRhino.Do(() => Doc.ModelSpaceHatchScalingEnabled = isScaling);
        Walls(0, 0, 6, 4);
        Space(2, 2, "_Style=Room_with_lines");
        using System.Drawing.Bitmap paper = Paper(new Point3d(4.5, 2, 0), 10, 150);
        // 50 mm at 1:10 is 5 mm, or 30 pixels.
        double[] column = [.. Enumerable.Range(0, 300).Select(i => (double)paper.GetPixel(paper.Width / 2, (paper.Height / 2) - 150 + i).GetBrightness())];
        double light = column.Max();
        int lines = Enumerable.Range(1, 299).Count(i => column[i] < light - 0.05 && column[i - 1] >= light - 0.05);
        Assert.That(lines, Is.InRange(9, 11));
    }

    [Test]
    public void WithoutAHatchOnlyTheLabelIsLeft()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        OneAction(() => InWindow((w, _) =>
        {
            w.Select(Room);
            w.Type("pattern", SpacesDialog.NoHatch);
            Assert.That(w.Values.Select(v => v.Label), Does.Not.Contain("Hatch scale").And.Not.Contain("Hatch colour"));
        }));
        Assert.That((PartsOf(space, "Hatch").Length, PartsOf(space, "Label").Length), Is.EqualTo((0, 15)), "the 8 letters of New space are in the label too");
        OneAction(() => InWindow((w, _) =>
        {
            w.Select(Room);
            w.Type("text", "");
        }));
        AssertRight();
        Assert.That(PartsOf(space, "Line"), Has.Length.EqualTo(1), "something to select");
    }

    [Test]
    public void TheLabelHasTheValuesOfTheSpaceAndKeepsWhatItDoesNotKnow()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        foreach ((string key, string typed) in new[] { ("name", "Hall"), ("description", "Wide"), ("tag", "0.1") })
        {
            PanelTests.Change(ObjectKind.Space, [space], key, typed);
        }
        InWindow((w, _) => w.Type("text", "x"));
        Edit(Edits.ChangeStyle(Room, StyleNamed(Room) with { Text = "%<name>% %<description>% %<tag>% %<element.style.name>%\\n%<perimeter>%|%<height>%|%<volume>%|%<aera>%" }, ObjectKind.Space));
        Assert.That(Label(space), Is.EqualTo(new[] { "Hall Wide 0.1 Room", "18.8|3|63.27|%<aera>%" }));
    }

    [Test]
    public void NumbersHaveAsManyDecimalsAsTheModelShows()
    {
        Walls(0, 0, 6.123, 4);
        Guid space = Space(2, 2, "_Style=Room");
        string[] before = Label(space);
        OnRhino.Do(() => Doc.ModelDistanceDisplayPrecision = 5);
        OnRhino.WaitUntilIdle();
        AssertRight();
        Assert.That((before[1], Label(space)[1]), Is.EqualTo(("21.545 m²", "21.5451 m²")));
        Select(space);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void StylesAreMadeRenamedAndDeleted()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2);
        OneAction(() => InWindow((w, _) => w.New()));
        string added = StyleNames(ObjectKind.Space).Single(n => n is not (Start or Room or Lined));
        OneAction(() => PanelTests.Change(ObjectKind.Space, [space], "style", added));
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(added);
            w.Delete();
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty, "a space has this style");
            w.Select(added, "Corridor");
            w.Rename();
        }));
        Assert.That(Setting(space, "style")!.GetValue<string>(), Is.EqualTo("Corridor"));
    }

    [TestCase("hatch_scale", "0")]
    [TestCase("text_height", "0")]
    public void AnImpossibleValueIsRefusedWithAMessage(string key, string typed) => InWindow((w, draft) =>
    {
        w.Select(Lined);
        w.Type(key, typed);
        Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
        Assert.That(draft.Edits, Is.Empty);
    });
}
