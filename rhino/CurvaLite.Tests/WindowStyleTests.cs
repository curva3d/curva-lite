using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The window styles and their window.</summary>
public sealed class WindowStyleTests : WindowsTest
{
    [Test]
    public void AFileStartsWithThreeStyles()
    {
        Assert.That(StyleNames(ObjectKind.Window), Is.EqualTo(new[] { OneLeaf, TwoLeaves, FixedPane }));
        Type("_-WindowStyles");
        Assert.That(History, Does.Contain($"{FixedPane}: 1.2 m x 1.35 m"));
    }

    [Test]
    public void EveryValueOfAStyleCanBeChangedInItsWindow()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(3, 0), own = Window(1, 0, "_Width=0.8");
        OneAction(() => InWindow((w, draft) =>
        {
            Assert.That(w.Title, Is.EqualTo("Window styles"));
            Assert.That(w.Values.Select(v => v.Label), Does.Contain("Leaf 1").And.Not.Contain("Leaf 2").And.Not.Contain("Glazing bar width"));
            foreach ((string key, string typed) in new[]
            {
                ("width", "2"), ("height", "1200 mm"), ("leaves", "3"), ("leaf_2", "fixed"), ("leaf_3", "side_end"), ("frame_width", "0.06"),
                ("frame_depth", "0.09"), ("frame_material", "aluminium"), ("leaf_width", "0.05"), ("leaf_depth", "0.08"), ("glass_thickness", "0.03"),
                ("bar_rows", "1"), ("bar_columns", "1"), ("bar_width", "0.02"), ("interior_sill", "No"), ("sill_projection", "0.1"),
            })
            {
                w.Type(key, typed);
                Assert.That(draft.Error, Is.Null, key);
            }
            Assert.That(w.Chosen, Is.Not.Null);
        }));
        WindowStyle made = Starting(OneLeaf);
        // Lists in two records are only equal when they are the same list.
        WindowStyle expected = new(
            OneLeaf, 2, 1.2, ["side_start", "fixed", "side_end"], 0.06, 0.09, "aluminium", 0.05, 0.08, 0.03, 1, 1, 0.02, false, true, 0.1, Handle: true, HandlePlate: "rectangle") { BarsOnLeaf = true };
        Assert.That(Edits.Json(made).ToJsonString(), Is.EqualTo(Edits.Json(expected).ToJsonString()));
        // The window with bars on its leaf also cuts the place of its outside sill: 30 mm high, 30 mm wider at each side.
        AssertVolume(wall, (6 * 0.3 * 2.7) - ((2 + 0.8) * 1.2 * 0.3) - ((2 + 0.8 + (4 * 0.03)) * 0.03 * 0.105));
        AssertFrame(own, 0.6, 1.4, 0.9, 2.1);
        Assert.That(PartsOf(window, "Sash"), Has.Length.EqualTo(8));
        Assert.That(PartsOf(window, "Sill"), Has.Length.EqualTo(1));
        Assert.That(PartsOf(window, "Glazing bars"), Is.Not.Empty);
    }

    [TestCase("width", "0.2")]
    [TestCase("height", "0.15")]
    [TestCase("glass_thickness", "0.2")]
    [TestCase("bar_columns", "40")]
    [TestCase("frame_width", "wide")]
    [TestCase("height", "-1")]
    public void AnImpossibleSizeIsRefusedWithAMessage(string key, string typed)
    {
        Wall(0, 0, 4, 0);
        Window(2, 0);
        string before = State();
        InWindow((w, draft) =>
        {
            string[] shown = [.. w.Values.Select(v => v.Value)];
            w.Type(key, typed);
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
            TestContext.Out.WriteLine($"{key} {typed}: {draft.Error}");
            Assert.That(w.Values.Select(v => v.Value), Is.EqualTo(shown), "the old values are back");
            Assert.That(draft.Edits, Is.Empty);
        });
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void AnImpossibleSizeOfOneWindowIsRefusedWithAMessage()
    {
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0);
        string before = State();
        CoreException? error = null;
        OnRhino.Do(() => error = Assert.Throws<CoreException>((Action)(() =>
            Models.For(Doc).Edit([Edits.Change(ObjectKind.Window, [window], "height", 0.1)]))));
        Assert.That(error!.Message, Is.Not.Empty);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void AStyleInUseCannotBeDeletedAndANewNameGoesToItsWindows()
    {
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0, "_Style=Two_leaves");
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(TwoLeaves);
            w.Delete();
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
            w.Select(TwoLeaves, "Bedroom");
            w.Rename();
            w.Select(FixedPane);
            w.Delete();
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(StyleNames(ObjectKind.Window), Is.EqualTo(new[] { OneLeaf, "Bedroom" }));
        Assert.That(Setting(window, "style")!.GetValue<string>(), Is.EqualTo("Bedroom"));
    }
}
