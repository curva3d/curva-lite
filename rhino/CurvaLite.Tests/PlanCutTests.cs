using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Plan cut elevation, as docs/behaviour/31 says: by level, in the middle, or at a height.</summary>
public sealed class PlanCutTests : WindowsTest
{
    private static void Cut(Guid id, ObjectKind kind, string way) => PanelTests.Change(kind, [id], "plan_cut", way);

    /// <summary>A window from 1.8 to 2.7 m high, above the cut at 1.4.</summary>
    private Guid HighWindow(double x)
    {
        Guid window = Window(x, 0);
        ChangeWindow(window, "elevation", 1.8);
        ChangeWindow(window, "height", 0.9);
        return window;
    }

    private static void SaveView(string name) => OnRhino.Do(() =>
    {
        if (Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES") is { Length: > 0 } folder)
        {
            RhinoView top = View("Top");
            using System.Drawing.Bitmap picture = top.CaptureToBitmap(top.ActiveViewport.Size, DisplayModeDescription.FindByName("Wireframe"));
            picture.Save(Path.Combine(folder, name));
        }
    });

    [Test]
    public void AHighWindowIsInAPlanDrawingWithItsHoleAndItsSwing()
    {
        Wall(0, 0, 4, 0);
        Guid window = HighWindow(2);
        Guid by = Plan(-1, -1, 5, 2, 10, 0);
        Assert.That((IsFilled(by, 3, 1), Parts(by, PartKind.Symbol).Length), Is.EqualTo((true, 0)));
        OneAction(() => Cut(window, ObjectKind.Window, "Middle"));
        Assert.That(Note(by), Does.Contain("Out of date"));
        Guid middle = Plan(-1, -1, 5, 2, 20, 0);
        Assert.That(Parts(middle, PartKind.Symbol), Is.Not.Empty, "its swing");
        Assert.That(HasLine(middle, PartKind.Cut, 3, 0.85), Is.False, "the wall is open");
        Assert.That(HasLine(middle, PartKind.Cut, 1.5, 0.85), "and goes on beside it");
        Assert.That(IsFilled(middle, 1.5, 1));
        Assert.That(IsFilled(middle, 3, 0.9), Is.False);
        SavePicture("plan-cut-middle.png", new BoundingBox(9.5, -0.5, 0, 26.5, 3.5, 0));
        Guid lowCut = Window(0.8, 0);
        Guid low = Plan(-1, -1, 5, 2, 30, 0);
        int Cuts(double from, double to) => Parts(low, PartKind.Cut).Count(c => c.GetBoundingBox(true) is var b && b.Min.X > from && b.Max.X < to);
        Assert.That(Cuts(2.3, 3.7), Is.GreaterThan(0), "its frame is cut");
        Assert.That(Cuts(2.3, 3.7), Is.EqualTo(Cuts(1.1, 2.5) + 2), "like that of a window at the usual height, and the handle in the middle with its plate");
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(lowCut)), Is.Not.Null);
    }

    [Test]
    public void AHighWindowShowsInAFloorPlanAndCanBePicked()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid window = HighWindow(2);
        Show("Top", new BoundingBox(0, -1, 0, 4, 1.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        PlanLines Seen() => OnRhino.Get(() =>
        {
            RhinoViewport view = View("Top").ActiveViewport;
            PlanLines lines = new();
            lines.Find(Models.Find(Doc), LevelViews.Cut(Doc, view)!);
            return lines;
        });
        bool HasAbove() => OnRhino.Get(() => new PlanLines().HasAbove(Doc, View("Top").ActiveViewport, window));
        Assert.That((Seen().Own.Length, HasAbove()), Is.EqualTo((0, false)));
        Point3d besideFrame = new(2, 0.1, 1.4);
        Assert.That(IsSeen("Top", besideFrame, "Wireframe"), "the wall is filled");
        Cut(window, ObjectKind.Window, "Middle");
        PlanLines seen = Seen();
        Assert.That((seen.Own.Length, HasAbove()), Is.EqualTo((1, true)));
        Assert.That(seen.Own[0].Swing, Is.Not.Empty);
        (double whole, double open, int holes) = OnRhino.Get(() =>
        {
            Limit at = new(new Point3d(0, 0, 1.4), -Vector3d.ZAxis, false);
            CutFace Face(IReadOnlyDictionary<Guid, PlanHoles>? of) => CutFaces.Of([Doc.Objects.FindId(wall)], at, of).Single().Face;
            double Area(CutFace f) => f.Fills.Sum(m => AreaMassProperties.Compute(m).Area);
            return (Area(Face(null)), Area(Face(seen.Holes)), Face(seen.Holes).Holes.Length);
        });
        Assert.That(whole - open, Is.EqualTo(1.2 * 0.3).Within(1e-6));
        Assert.That(holes, Is.EqualTo(1));
        Select();
        Assert.That(IsSeen("Top", besideFrame, "Wireframe"), Is.False, "its hole is empty");
        SaveView("plan-cut-view.png");
    }

    [Test]
    public void AnOpeningMakesAHoleAtAHeight()
    {
        Wall(0, 0, 4, 0);
        Guid opening = Opening(2, 0);
        PanelTests.Change(ObjectKind.Opening, [opening], "elevation", "1.8");
        PanelTests.Change(ObjectKind.Opening, [opening], "height", "0.6");
        Cut(opening, ObjectKind.Opening, "A height");
        Guid none = Plan(-1, -1, 5, 2, 10, 0);
        Assert.That(IsFilled(none, 3, 1), "1.2 m does not go through it");
        OneAction(() => PanelTests.Change(ObjectKind.Opening, [opening], "plan_cut_height", "2"));
        Guid plan = Plan(-1, -1, 5, 2, 20, 0);
        Assert.That((IsFilled(plan, 3, 1), IsFilled(plan, 1.5, 1)), Is.EqualTo((false, true)));
        Assert.That(SettingField.OfNew(ObjectKind.Opening).Select(f => f.Key), Does.Not.Contain("plan_cut"));
    }

    [TestCase("Window")]
    [TestCase("Opening")]
    public void AHoleAboveTheCutIsDashedOnlyWhenItsPlanVisibilityHasTheOverhead(string kind)
    {
        Wall(0, 0, 4, 0);
        bool isWindow = kind == "Window";
        ObjectKind of = isWindow ? ObjectKind.Window : ObjectKind.Opening;
        Guid hole = isWindow ? HighWindow(2) : Opening(2, 0);
        if (!isWindow)
        {
            PanelTests.Change(of, [hole], "elevation", "1.8");
            PanelTests.Change(of, [hole], "height", "0.6");
        }
        Show("Top", new BoundingBox(0, -1, 0, 4, 1.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        bool IsAbove() => OnRhino.Get(() => new PlanLines().HasAbove(Doc, View("Top").ActiveViewport, hole));
        Assert.That(IsAbove(), Is.False, "it starts as projection: not shown above the cut");
        OneAction(() => PanelTests.Change(of, [hole], "plan_visibility", "Projection with overhead"));
        Assert.That(IsAbove(), Is.True);
    }
}
