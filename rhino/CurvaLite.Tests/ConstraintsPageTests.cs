using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The page Constraints, with both links; the snap radius and the label of guides from curves.</summary>
public sealed class ConstraintsPageTests : GuidesTest
{
    private static Guid Line(double x1, double y1, double x2, double y2) =>
        OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)));

    private static void OnPage(Guid[] ids, Action<ConstraintsPage> use) => OnRhino.Do(() =>
    {
        ConstraintsPage page = new();
        page.Use(Doc, ids);
        use(page);
    });

    [Test]
    public void BothLinksAreOnTheOnePageAndOnAtTheStart()
    {
        Guid wall = Wall(0, 0, 0, 6);
        Guid box = AddBox(-0.5, -0.5, 0, 0, 0.5, 1);
        OnPage([wall], p => Assert.That((p.Box.Checked, p.LevelBox.Checked, p.LevelBox.Enabled), Is.EqualTo((true, true, true))));
        OnPage([box], p => Assert.That((p.Box.Checked, p.LevelBox.Enabled), Is.EqualTo((true, false)), "a plain object has no level link"));
        OnPage([wall, box], p => Assert.That(p.LevelBox.Checked, Is.True));
    }

    [Test]
    public void LinkToGuidesOffLetsGoAndOnFollowsAgain()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid wall = Wall(0, 0, 0, 6);
        Guid box = AddBox(-0.5, -0.5, 0, 0, 0.5, 1);
        OnPage([wall, box], p => p.Box.Checked = false);
        OnPage([wall], p => Assert.That(p.Box.Checked, Is.False));
        MoveWithRhino([guide], 2);
        Assert.That(Box(wall).Center.X, Is.EqualTo(0).Within(1e-6));
        MoveWithRhino([guide], -2);
        OnPage([wall, box], p => p.Box.Checked = true);
        MoveWithRhino([guide], 2);
        Assert.That(Box(wall).Center.X, Is.EqualTo(2).Within(1e-6), "it follows again");
        OnPage([wall], p => Assert.That(p.Box.Checked, Is.True));
    }

    [Test]
    public void LinkToLevelsIsTheSettingOfTheObjectAndOneUndoStep()
    {
        Guid[] walls = [Wall(0, 0, 4, 0), Wall(0, 3, 4, 3)];
        Guid column = Column(2, 2);
        OneAction(() => OnPage([.. walls, column], p => p.LevelBox.Checked = false));
        Assert.That(new[] { walls[0], walls[1], column }.Select(w => Setting(w, "link_to_level")!.GetValue<bool>()), Is.All.False);
        OnPage([walls[0]], p => Assert.That(p.LevelBox.Checked, Is.False));
        OnPage([walls[0], column], p => p.LevelBox.Checked = true);
        Assert.That(Setting(column, "link_to_level")!.GetValue<bool>());
        OnPage([walls[0], walls[1]], p => Assert.That(p.LevelBox.Checked, Is.Null.Or.False));
    }

    [Test]
    public void ANewGuideStyleStartsWithAThousandthOfAnUnitAndTheFirstKeepsAMillimetre()
    {
        InWindow(ObjectKind.Guide, draft => new GuidesDialog(Doc, draft), (w, draft) => w.New());
        GuideStyle[] styles = OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Guide).Cast<GuideStyle>().ToArray());
        Assert.That(styles.Single(s => s.Name == "New style").SnapRadius, Is.EqualTo(0.001 / OnRhino.Get(() => Units.Of(Doc).Scale)).Within(1e-12));
        Assert.That(styles[0].SnapRadius, Is.EqualTo(0.001).Within(1e-12));
    }

    [Test]
    public void TheSnapRadiusOfAStyleSaysHowNearAnObjectMustBe()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid near = AddBox(0.004, 2, 0, 0.5, 2.5, 1);
        MoveWithRhino([guide], 2);
        Assert.That(Box(near).Min.X, Is.EqualTo(0.004).Within(1e-6), "4 mm is further than 1 mm");
        MoveWithRhino([guide], -2);
        OneAction(() => InWindow(ObjectKind.Guide, draft => new GuidesDialog(Doc, draft), (w, draft) =>
        {
            Assert.That(w.Values.Select(v => v.Label), Does.Contain("Snap radius"));
            w.Type("snap_radius", "5 mm");
            Assert.That(draft.Error, Is.Null);
            w.Type("snap_radius", "0");
            Assert.That(draft.Error, Does.Contain("snap radius"));
            w.Type("snap_radius", "5 mm");
        }));
        Assert.That(((GuideStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Guide).Single())).SnapRadius, Is.EqualTo(0.005).Within(1e-9));
        MoveWithRhino([guide], 2);
        Assert.That(Box(near).Min.X, Is.EqualTo(2.004).Within(1e-6), "now 4 mm is near enough");
    }

    [Test]
    public void TheLabelsOfAStyleTakeItsFont()
    {
        Guide(0, -1, 0, 7);
        OneAction(() => InWindow(ObjectKind.Guide, draft => new GuidesDialog(Doc, draft), (w, draft) =>
        {
            Assert.That(w.Values.Select(v => v.Label), Does.Contain("Font"));
            w.Type("font", "Courier New");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(((GuideStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Guide).Single())).Font, Is.EqualTo("Courier New"));
    }

    [Test]
    public void GuidesFromCurvesAskForTheFirstLabelAndCountOnFromIt()
    {
        Guid[] lines = [Line(0, 0, 0, 4), Line(3, 0, 3, 4), Line(6, 0, 6, 4)];
        Select(lines);
        OneAction(() => Type("_-Guide _FromCurves G3 _Enter"));
        Assert.That(Ids(ObjectKind.Guide).Select(GuideLabelOf).Order(), Is.EqualTo(new[] { "G3", "G4", "G5" }));
        Select(Line(9, 0, 9, 4));
        OneAction(() => Type("_-Guide _FromCurves _Enter _Enter"));
        Assert.That(Ids(ObjectKind.Guide).Select(GuideLabelOf), Does.Contain("G1"), "the offered label is used on Enter");
    }
}
