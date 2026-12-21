using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The curtain wall styles and their window.</summary>
public sealed class CurtainWallStyleTests : CurtainWallsTest
{
    [Test]
    public void AFileStartsWithTwoStyles()
    {
        Assert.That(StyleNames(ObjectKind.CurtainWall), Is.EqualTo(new[] { Glass, Spandrels }));
        Type("_-CurtainWallStyles");
        Assert.That(History, Does.Contain($"{Glass}: 3 m"));
    }

    [Test]
    public void EveryValueOfAStyleCanBeChangedInItsWindow()
    {
        Guid wall = Curtain("0,0", "6,0");
        CurtainWallStyle expected = new(Glass, 5, 1, 2.5, 0.8, 0.06, 0.2, 0.07, 0.1, false, true, 0.03, 0.04, 0.01, CurtainWallStyle.Transoms);
        OneAction(() => InWindow((w, draft) =>
        {
            Assert.That(w.Title, Is.EqualTo("Curtain wall styles"));
            foreach ((string key, string typed) in new[]
            {
                ("height", "5"), ("cell_width", "1000 mm"), ("storey_height", "2.5"), ("spandrel_height", "80 cm"), ("mullion_width", "60 mm"),
                ("mullion_depth", "0.2"), ("transom_width", "70 mm"), ("transom_depth", "0.1"), ("through", CurtainWallStyle.Transoms),
                ("cap_depth", "30 mm"), ("mullion_caps", "No"), ("glass_thickness", "40 mm"), ("glass_gap", "10 mm"),
            })
            {
                string before = Edits.Json(w.Chosen!).ToJsonString();
                w.Type(key, typed);
                Assert.That(draft.Error, Is.Null, key);
                Assert.That(Edits.Json(w.Chosen!).ToJsonString(), Is.Not.EqualTo(before), key);
            }
        }));
        Assert.That(StyleNamed(Glass), Is.EqualTo(expected));
        Assert.That(Box(wall).Max.Z, Is.EqualTo(5).Within(1e-5));
        // Six columns and two storeys, each with a pane, the glass of a spandrel and the panel behind that.
        Assert.That(Panels(wall), Has.Length.EqualTo(6 * 2 * 3));
    }

    [Test]
    public void ASplitStyleGivesEachPartCellsOfItsOwn()
    {
        Guid wall = Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, draft) => w.Type("height", "6")));
        int whole = Panels(wall).Length;
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("split", "stacked");
            Assert.That(draft.Error, Is.Null);
            w.Type("parts", "50%, 1 m; rest, 3 m");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(StyleNamed(Glass).Split!.Stacked);
        Assert.That(StyleNamed(Glass).Split!.Parts, Has.Length.EqualTo(2));
        Assert.That(Panels(wall).Length, Is.Not.EqualTo(whole));
        Assert.That(Box(wall).Max.Z, Is.EqualTo(6).Within(1e-5));
        InWindow((w, draft) =>
        {
            w.Type("parts", "1 m, 1 m; rest, 1 m");
            Assert.That(draft.Error, Does.Contain("at least 2400 mm"));
        });
    }

    [Test]
    public void TheDepthOfCapsIsOnlyShownWhenThereAreCaps() => InWindow((w, _) =>
    {
        bool IsShown() => w.Values.Any(v => v.Label == "Cap depth");
        Assert.That(IsShown());
        w.Type("mullion_caps", "No");
        Assert.That(IsShown());
        w.Type("transom_caps", "No");
        Assert.That(IsShown(), Is.False);
    });

    [Test]
    public void StylesAreMadeRenamedAndDeleted()
    {
        Guid wall = Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, _) =>
        {
            w.New();
            w.Type("cell_width", "2");
        }));
        string added = StyleNames(ObjectKind.CurtainWall).Single(n => n is not (Glass or Spandrels));
        OneAction(() => PanelTests.Change(ObjectKind.CurtainWall, [wall], "style", added));
        Assert.That(Grid(wall), Is.EqualTo((3, 1)));
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(added);
            w.Delete();
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty, "a curtain wall has this style");
            w.Select(added, "Wide");
            w.Rename();
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(Setting(wall, "style")!.GetValue<string>(), Is.EqualTo("Wide"));
        OneAction(() => PanelTests.Change(ObjectKind.CurtainWall, [wall], "style", Glass));
        OneAction(() => InWindow((w, _) =>
        {
            w.Select("Wide");
            w.Delete();
        }));
        Assert.That(StyleNames(ObjectKind.CurtainWall), Is.EqualTo(new[] { Glass, Spandrels }));
    }

    [TestCase("height", "0.05")]
    [TestCase("height", "3.08")]
    [TestCase("cell_width", "0.5")]
    [TestCase("storey_height", "2")]
    [TestCase("spandrel_height", "0.05")]
    [TestCase("mullion_width", "0.3")]
    [TestCase("mullion_depth", "0.01")]
    [TestCase("transom_width", "thick")]
    [TestCase("transom_depth", "1")]
    [TestCase("cap_depth", "0.2")]
    [TestCase("glass_thickness", "1 mm")]
    [TestCase("glass_gap", "0.1")]
    public void AnImpossibleSizeIsRefusedWithAMessage(string key, string typed)
    {
        Curtain("0,0", "6,0");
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
