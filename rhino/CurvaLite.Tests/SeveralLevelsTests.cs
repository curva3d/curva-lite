using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Several levels at once, copies, sub-levels, offsets and boundaries of buildings: docs/behaviour 36.</summary>
public sealed class SeveralLevelsTests : LevelsTest
{
    private static Guid BuildingId() => OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Id);

    private static string Rows() => string.Join("\n", OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels.Select(l => $"{l.Name}|{l.Elevation:0.##}")));

    [Test]
    public void SeveralLevelsComeInOneStepAndTheNumberOfALevelThatIsThereIsSkipped()
    {
        Guid building = BuildingId();
        AddLevelsWindowValues values = new(building, null, 3, "Floor %<startNumber>%", 1, 3.0, 1.4, -0.35, -0.05, false, 3.0);
        OneAction(() => InPanel(p => p.AddLevelsWith(values)));
        Assert.That(Rows(), Is.EqualTo("Floor 1|0\nFloor 2|3\nFloor 3|6\nFloor 4|9"));
        // New levels start with the offsets of the window, and the link switch on.
        Level added = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[1]);
        Assert.That((added.TopOffset, added.BottomOffset, added.Linked), Is.EqualTo((-0.35, -0.05, true)));
    }

    [Test]
    public void TheWindowShowsWhatItWouldMakeAndRedForAnElevationThatIsTaken()
    {
        AddLevelsWindow.Line[] lines = [];
        OnRhino.Do(() =>
        {
            AddLevelsWindow window = new(Doc, LevelStore.Of(Doc).List, new AddLevelsWindowValues(BuildingId(), Count: 2, StartElevation: 0));
            lines = [.. window.Lines];
            Assert.That(window.Message, Is.Empty);
            window.Count.Text = "x";
            Assert.That(window.Message, Is.Not.Empty);
            window.Count.Text = "3";
            window.Direction.SelectedIndex = 1;
            Assert.That(window.Lines.Select(l => l.Name), Is.EqualTo(new[] { "Level 00", "Level -01", "Level -02" }));
        });
        Assert.That(lines.Select(l => (l.Name, l.Clashes)), Is.EqualTo(new[] { ("Level 00", true), ("Level 01", false) }));
    }

    [Test]
    public void ALevelAndABuildingCanBeCopied()
    {
        OneAction(() => On("Floor 1", (p, _) => p.Duplicate()));
        Assert.That(Rows(), Is.EqualTo("Floor 1|0\nFloor 1 - Copy 01|0"));
        OneAction(() => On("Building", (p, _) => p.Duplicate()));
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings.Length), Is.EqualTo(2));
    }

    [Test]
    public void ASubLevelStartsOneMetreAboveItsLevelAndCountsNoOffsets()
    {
        OneAction(() => On("Floor 1", (p, _) => p.AddSubLevel()));
        Level sub = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels.Single(l => l.Parent is not null));
        Assert.That((sub.Elevation, sub.TopOffset, sub.BottomOffset), Is.EqualTo((1.0, 0.0, 0.0)));
    }

    [Test]
    public void TheOffsetsAreColumnsOfTheList()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        string shown = "";
        InPanel(p => shown = string.Join("|", p.Rows.Where(r => r.Level is not null).Select(r => r.TopOffset + "/" + r.BottomOffset)));
        Assert.That(shown, Does.Contain("-0.35 m/-0.05 m"));
        Assert.That(Type("Floor 2", r => r.TopOffset = "-0.5"), Is.Empty);
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[1].TopOffset), Is.EqualTo(-0.5));
    }

    [Test]
    public void ABuildingCanBeShownAloneWithItsBoundary()
    {
        Activate("Front");
        Guid inside = OnRhino.Get(() => Doc.Objects.AddBox(new Box(new BoundingBox(1, 1, 0, 2, 2, 1))));
        Guid outside = OnRhino.Get(() => Doc.Objects.AddBox(new Box(new BoundingBox(20, 1, 0, 21, 2, 1))));
        On("Building", (p, _) => p.AddLevel());
        OnRhino.Do(() => LevelActions.SetRectangle(Doc, BuildingId(), new Point3d(0, 0, 0), new Point3d(5, 5, 0)));
        string said = "";
        On("Building", (p, _) =>
        {
            p.IsolateBuilding();
            said = p.Message;
        });
        string state = OnRhino.Get(() => $"outside hidden {LevelViews.IsOutsideHidden(Doc.Views.ActiveView!.ActiveViewport)}, pieces {LevelViews.Pieces(Doc, Doc.Views.ActiveView.ActiveViewport)?.Length}, boundary {LevelStore.Of(Doc).List.Buildings[0].Boundary?.Length}, said {said}");
        string limits = OnRhino.Get(() =>
        {
            Rhino.DocObjects.RhinoObject item = Doc.Objects.FindId(outside);
            Piece[]? seen = SeenSpace.In(Doc, Doc.Views.ActiveView!.ActiveViewport);
            string direct = $"Shows {SeenSpace.Shows(item, Doc.Views.ActiveView!.ActiveViewport)}, Of {SeenSpace.Of(item, Doc.Views.ActiveView!.ActiveViewport, seen!).Length}, doc {item.Document is not null}, hidesSection {SectionViews.Hides(item, Doc.Views.ActiveView!.ActiveViewport)}; ";
            return direct + string.Join("; ", seen![0].Limits.Select(l => $"{l.Keeps} at {l.Point} place {l.Place:0.##} reach {SeenSpace.Reach(item, l.Keeps)} has {seen![0].Has(item)}"))+ " | pieces " + seen.Length;
        });
        state += ", limits " + limits;
        bool Shows(Guid id) => OnRhino.Get(() => SeenSpace.Shows(Doc.Objects.FindId(id), Doc.Views.ActiveView!.ActiveViewport));
        Assert.That((Shows(inside), Shows(outside)), Is.EqualTo((true, false)), state);
        // The surroundings are a switch of their own: isolating has turned it on, and pressing again shows them.
        On("Building", (p, _) => p.ToggleOutside());
        Assert.That((Shows(inside), Shows(outside)), Is.EqualTo((true, true)));
        On("Building", (p, _) => p.ToggleOutside());
        Assert.That((Shows(inside), Shows(outside)), Is.EqualTo((true, false)));
    }

    [Test]
    public void AnOutlineThatIsNotConvexIsRefusedAndNothingChanges()
    {
        string before = State();
        Point3d[] dent = [new(0, 0, 0), new(4, 0, 0), new(1, 1, 0), new(0, 4, 0)];
        Assert.That(OnRhino.Get(() => Guard.Run(() => LevelActions.SetBoundary(Doc, BuildingId(), dent))), Is.False);
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void ASwitchOfOneOfSeveralSelectedRowsIsSetForAllInOneStep()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        On("Floor 1", (p, _) => p.AddLevel());
        OneAction(() => InPanel(p =>
        {
            p.SelectRows(p.Rows.Where(r => r.Level is not null).Select(r => r.Id));
            p.Rows.First(r => r.Name.Trim() == "Floor 2").Linked = false;
        }));
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels.Select(l => l.Linked).Distinct().ToArray()), Is.EqualTo(new[] { false }));
    }

    [Test]
    public void ElevationsStartFromZeroAndTheChoiceIsKeptInTheFile()
    {
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeBuilding(BuildingId(), "elevation", 10.0)));
        string zero = Shown();
        OnRhino.Do(() => ElevationBase.Set(Doc, false));
        string building = Shown();
        Assert.That(zero, Is.Not.EqualTo(building));
        Assert.That(OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[0].Elevation), Is.EqualTo(0.0));
        Assert.That(OnRhino.Get(() => Doc.Strings.GetValue("CurvaLite.ElevationsFromBuilding")), Is.EqualTo("yes"));
    }

    [Test]
    public void TheWindowStartsAsVisualArqDoes()
    {
        AddLevelsWindowValues values = new(Guid.NewGuid());
        Assert.That((values.Count, values.NameFormat, values.FirstNumber, values.Height, values.CutPlaneHeight, values.TopOffset, values.BottomOffset, values.IsDown),
            Is.EqualTo((1, "Level %<number>%", 0L, 3.0, 1.4, -0.35, -0.05, false)));
    }
}
