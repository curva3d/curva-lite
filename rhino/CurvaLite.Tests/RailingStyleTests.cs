using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The railing styles and their window.</summary>
public sealed class RailingStyleTests : RailingsTest
{
    [Test]
    public void AFileStartsWithTwoStyles()
    {
        Assert.That(StyleNames(ObjectKind.Railing), Is.EqualTo(new[] { BalusterStyle, BarStyle }));
        Type("_-RailingStyles");
        Assert.That(History, Does.Contain($"{BalusterStyle}: 1 m"));
    }

    [Test]
    public void EveryValueOfAStyleCanBeChangedInItsWindow()
    {
        Guid railing = Railing("0,0 3,0");
        OneAction(() => InWindow((w, draft) =>
        {
            Assert.That(w.Title, Is.EqualTo("Railing styles"));
            foreach ((string key, string typed) in new[]
            {
                ("height", "1100 mm"), ("post_spacing", "0.8"), ("post_size", "60 mm"), ("top_rail", "0.04"), ("spacing", "80 mm"),
                ("infill_diameter", "20 mm"), ("bottom_gap", "0.1"),
            })
            {
                w.Type(key, typed);
                Assert.That(draft.Error, Is.Null, key);
            }
        }));
        // The spacing is typed axis to axis: 80 mm between centres with a 20 mm baluster leaves a clear gap of 60 mm.
        Assert.That(StyleNamed(BalusterStyle), Is.EqualTo(new RailingStyle(BalusterStyle, 1.1, 0.04, 0.8, 0.06, "balusters", 0.06, 0.02, 0.1)));
        Assert.That((Posts(railing).Length, Infill(railing).Length), Is.EqualTo((5, 38)), "an axis spacing of 80 mm gives more balusters than the clear gap did");
        Assert.That((Infill(railing)[0].Min.Z, Infill(railing)[0].Max.Z, Box(railing).Max.Z),
            Is.EqualTo((0.1, 1.06, 1.1)).Using<double>((a, b) => Math.Abs(a - b) < 1e-5 ? 0 : 1));
    }

    [TestCase(RailingStyle.Glass)]
    [TestCase(RailingStyle.Mesh)]
    public void APanelOfGlassOrMeshTakesTheThicknessInsteadOfTheGapAndTheDiameter(string infill)
    {
        Guid railing = Railing("0,0 3,0");
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("infill", infill);
            Assert.That(draft.Error, Is.Null);
            string[] labels = [.. w.Values.Select(v => v.Label)];
            Assert.That(labels, Does.Contain("Panel thickness"));
            Assert.That(labels, Does.Not.Contain("Distance between balusters").And.Not.Contain("Baluster diameter"));
            w.Type("panel_thickness", "20 mm");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(StyleNamed(BalusterStyle).Infill, Is.EqualTo(infill));
        Assert.That(StyleNamed(BalusterStyle).PanelThickness, Is.EqualTo(0.02).Within(1e-9));
        Assert.That(Infill(railing), Is.Not.Empty);
        Assert.That(Infill(railing).All(p => p.Max.Y - p.Min.Y > 0.019 || p.Max.X - p.Min.X > 0.019), Is.True);
        AssertRight();
    }

    [Test]
    public void OnlyARailingWithBarsCanGoWithoutATopRail()
    {
        Guid railing = Railing("0,0 3,0");
        OneAction(() => InWindow((w, draft) =>
        {
            string[] Labels() => [.. w.Values.Select(v => v.Label)];
            Assert.That(Labels(), Is.EqualTo(new[] { "Height", "Distance of posts", "Size of posts", "Infill", "Top rail diameter", "Distance between balusters", "Baluster diameter", "Gap at the bottom" }));
            w.Type("infill", RailingStyle.Bars);
            w.Type("has_top_rail", "No");
            Assert.That(Labels(), Is.EqualTo(new[] { "Height", "Distance of posts", "Size of posts", "Infill", "Top rail", "Distance between bars", "Bar diameter", "Gap at the bottom" }));
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That((Rail(railing).Length, Infill(railing).Length), Is.EqualTo((0, 8)));
        Assert.That(Posts(railing)[0].Max.Z, Is.EqualTo(1).Within(1e-6));
        OneAction(() => InWindow((w, _) => w.Type("infill", RailingStyle.Balusters)));
        Assert.That((Rail(railing).Length, Infill(railing).Length), Is.EqualTo((1, 26)), "balusters get their rail back");
    }

    [Test]
    public void StylesAreMadeRenamedAndDeleted()
    {
        Guid railing = Railing(Corner);
        OneAction(() => InWindow((w, _) =>
        {
            w.New();
            w.Type("height", "1.2");
        }));
        string added = StyleNames(ObjectKind.Railing).Single(n => n is not (BalusterStyle or BarStyle));
        OneAction(() => PanelTests.Change(ObjectKind.Railing, [railing], "style", added));
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(added);
            w.Delete();
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty, "a railing has this style");
            w.Select(added, "High");
            w.Rename();
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(Setting(railing, "style")!.GetValue<string>(), Is.EqualTo("High"));
        OneAction(() => PanelTests.Change(ObjectKind.Railing, [railing], "style", BalusterStyle));
        OneAction(() => InWindow((w, _) =>
        {
            w.Select("High");
            w.Delete();
        }));
        Assert.That(StyleNames(ObjectKind.Railing), Is.EqualTo(new[] { BalusterStyle, BarStyle }));
    }

    [TestCase("height", "0.5")]
    [TestCase("post_spacing", "4")]
    [TestCase("post_size", "0.2")]
    [TestCase("top_rail", "0.2")]
    [TestCase("spacing", "20 mm")]
    [TestCase("infill_diameter", "0.1")]
    [TestCase("bottom_gap", "0.3")]
    [TestCase("post_size", "thick")]
    public void AnImpossibleSizeIsRefusedWithAMessage(string key, string typed)
    {
        Railing(Corner);
        string before = State();
        InWindow((w, draft) =>
        {
            w.Type(key, typed);
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(draft.Edits, Is.Empty);
        });
        Assert.That(State(), Is.EqualTo(before));
    }
}
