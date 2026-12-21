using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, hidden levels, live sections and drawings show of slabs.</summary>
public sealed class SlabViewTests : SlabsTest
{
    /// <summary>A slab that the cut of the ground floor goes through, with a hole.</summary>
    private Guid RaisedSlab() => WithHole("_Elevation 1.5");

    [TestCase("Wireframe")]
    [TestCase("Shaded")]
    public void AFloorPlanFillsASlabAndLeavesItsHoleOpen(string mode)
    {
        RaisedSlab();
        Show("Top", new BoundingBox(-1, -1, 0, 7, 5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(IsSeen("Top", new Point3d(1, 3.3, 1.4), mode), Is.True, "cut and filled");
        Assert.That(IsSeen("Top", new Point3d(2.5, 1.6, 1.4), mode), Is.False, "the hole");
    }

    [Test]
    public void ALiveSectionShowsTheLayersOfASlab()
    {
        Guid slab = WithHole();
        Guid line = Line(-1, 1.5, 7, 1.5, 3, 5);
        OnRhino.Do(() =>
        {
            Tracked cut = Models.Find(Doc)!.Get(line)!;
            SectionViews.Set(Doc, View("Front").ActiveViewport, cut);
            Limit limit = SeenSpace.In(Doc, View("Front").ActiveViewport)!.SelectMany(p => p.Limits).First(l => Math.Abs(l.Keeps.Y) > 0.9
                && Math.Abs(l.Point.Y - 1.5) < 0.01);
            CutFace face = CutFaces.Of([Doc.Objects.FindId(slab)], limit).Single().Face;
            Assert.That(face.Outlines, Has.Length.EqualTo(2), "on both sides of the hole");
            (double, double, double)[] layers = [.. face.Layers.Select(l =>
                (Math.Round(Math.Min(l.FromX, l.ToX), 5), Math.Round(Math.Max(l.FromX, l.ToX), 5), Math.Round(l.FromZ, 5)))];
            Assert.That(layers, Is.EquivalentTo(new[] { (0, 2, -0.06), (3, 6, -0.06), (0, 2, -0.09), (3, 6, -0.09) }));
            Assert.That(face.Layers.Select(l => Math.Abs(l.FromY - 1.5)), Is.All.LessThan(1e-6));
        });
        Show("Front", new BoundingBox(0.8, 1, -0.2, 1.2, 2, 0.05));
        // Along a line down through the slab, the two lines between the layers look other than the fill.
        System.Drawing.Color[] down = [.. Enumerable.Range(0, 60).Select(i => Colour("Front", new Point3d(1, 1.5, -0.04 - (i * 0.001))))];
        System.Drawing.Color fill = down[0];
        Assert.That(down.Select((c, i) => (c, i)).Where(p => p.c != fill).Select(p => Math.Round((p.i + 40) / 10.0)).Distinct(),
            Is.EqualTo(new[] { 6.0, 9 }));
    }

    [Test]
    public void ALiveSectionShowsTheLayersOfAWallButNotInItsDoor()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 6,0 _Enter _Enter", ObjectKind.Wall);
        Door(3, 0);
        double[] Cut(double x)
        {
            Guid line = Line(x, -2, x, 2, x + 2, 0);
            return OnRhino.Get(() =>
            {
                SectionViews.Set(Doc, View("Front").ActiveViewport, Models.Find(Doc)!.Get(line)!);
                Limit limit = SeenSpace.In(Doc, View("Front").ActiveViewport)!.SelectMany(p => p.Limits).First(l => Math.Abs(l.Keeps.X) > 0.9
                    && Math.Abs(l.Point.X - x) < 0.01);
                CutFace face = CutFaces.Of([Doc.Objects.FindId(wall)], limit).Single().Face;
                Assert.That(face.Layers.Select(l => Math.Abs(l.FromX - x)), Is.All.LessThan(1e-6));
                Assert.That(face.Layers.Select(l => Math.Max(l.FromZ, l.ToZ)), Is.All.EqualTo(2.7).Within(1e-5));
                return face.Layers.Select(l => Math.Round(Math.Min(l.FromZ, l.ToZ), 4)).ToArray();
            });
        }
        int between = OnRhino.Get(() => ((LayerStyle)StyleStore.AllOf(Doc, ObjectKind.Wall).Single(s => s.Name == "Outside wall 350 mm")).Layers.Length) - 1;
        Assert.That(between, Is.Positive);
        Assert.That(Cut(1), Is.EqualTo(Enumerable.Repeat(0.0, between)));
        Assert.That(Cut(3), Is.EqualTo(Enumerable.Repeat(2.0, between)), "only above the door");
    }

    [Test]
    public void APlanDrawingShowsTheFloorSlabAsTheFloorPlanDoes()
    {
        Slab(0, 0, 6, 4);
        Wall(1, 2, 3, 2);
        BoundingBox reach = Reach(Plan(-1, -1, 7, 5, 20, 0));
        Assert.That(reach.Max.X - reach.Min.X, Is.EqualTo(6).Within(1e-3));
        Assert.That(reach.Max.Y - reach.Min.Y, Is.EqualTo(4).Within(1e-3));
    }

    [Test]
    public void ALiveSectionFillsASlabInEveryMode()
    {
        WithHole();
        Guid line = Line(-1, 1.5, 7, 1.5, 3, 5);
        Section(line, p => p.Set());
        string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
        foreach (string mode in new[] { "Wireframe", "Shaded", "Ghosted", "Rendered", "Technical", "Arctic" })
        {
            Assert.That(IsSeen(view, new Point3d(1, 1.5, -0.2), mode), Is.True, mode);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AHiddenLevelTakesItsSlabsAway(bool isSelected)
    {
        Guid upper = AddLevel(3);
        Guid ground = Slab(0, 0, 4, 3, "_Alignment _Bottom"), above = Slab(5, 0, 9, 3, "_Alignment _Bottom _Elevation 3");
        Show("Front", new BoundingBox(-1, 0, -0.5, 10, 3, 4));
        if (isSelected)
        {
            Select(ground, above);
        }
        bool[] Seen() => [IsSeen("Front", new Point3d(2, 0, 0.2)), IsSeen("Front", new Point3d(7, 0, 3.2))];
        Assert.That(Seen(), Is.EqualTo(new[] { true, true }));
        Type(LevelName(upper), r => r.Visible = false);
        Assert.That(Seen(), Is.EqualTo(new[] { true, false }));
        Type(LevelName(upper), r => r.Visible = true);
        Assert.That(Seen(), Is.EqualTo(new[] { true, true }));
    }

    [Test]
    public void APlanDrawingShowsSlabs()
    {
        RaisedSlab();
        Slab(1, 5, 4, 7, "_Alignment _Bottom");
        Guid plan = Plan(-1, -1, 8, 8, 12, 0);
        Assert.That((IsFilled(plan, 2, 4), IsFilled(plan, 3.5, 2.5)), Is.EqualTo((true, false)), "cut, with its hole");
        Assert.That(HasLine(plan, PartKind.Cut, 3.5, 2), "the edge of the hole");
        Assert.That(HasLine(plan, PartKind.Beyond, 3.5, 6), "the slab under the cut");
        Assert.That(IsFilled(plan, 3.5, 7), Is.False);
        Assert.That(Parts(plan, PartKind.Layer), Is.Empty, "layers lie flat, so a plan has no line between them");
        Assert.That(Parts(plan, PartKind.Beyond).Sum(p => ((Curve)p).GetLength()), Is.EqualTo(10).Within(0.01), "nothing is drawn twice");
    }

    [Test]
    public void ASectionDrawingShowsTheLayersAsLines()
    {
        WithHole();
        Slab(0, 8, 6, 9);
        Line(-1, 1.5, 7, 1.5, 3, 12, "A");
        Guid drawn = SectionOf("A", 12, 0);
        Assert.That((IsFilled(drawn, 2, -0.2), IsFilled(drawn, 3.5, -0.2), IsFilled(drawn, 5, -0.2)), Is.EqualTo((true, false, true)));
        Curve[] layers = [.. Parts(drawn, PartKind.Layer).Cast<Curve>()];
        Assert.That(layers.Select(l => Math.Round(l.GetLength(), 3)), Is.EquivalentTo(new[] { 2.0, 3, 2, 3 }));
        Assert.That(layers.Select(l => Math.Round(l.PointAtStart.Y, 3)).Distinct(), Is.EquivalentTo(new[] { -0.06, -0.09 }));
        Assert.That(HasLine(drawn, PartKind.Cut, 1, -0.2), "its side");
        Guid slab = Ids(ObjectKind.Slab)[0];
        Assert.That(Note(drawn), Is.EqualTo("Up to date."));
        Set(slab, "style", Concrete);
        Assert.That(Note(drawn), Does.Contain("Out of date"));
    }

    [Test]
    public void AWallInASlabStaysWholeAndTakesItsPlaceFromTheSlab()
    {
        Guid slab = Slab(0, 0, 6, 4);
        Guid wall = Make("_-Wall _Elevation -0.29 0,0.15 6,0.15 _Enter _Enter", ObjectKind.Wall);
        AssertVolume(slab, (24 - (6 * 0.3)) * Thick);
        AssertVolume(wall, 6 * 0.3 * 2.7);
    }

    [Test]
    public void AClickOnItsEdgeSelectsASlabAndShowsItsCorners()
    {
        Guid slab = WithHole();
        Show("Top", new BoundingBox(-1, -1, 0, 7, 5, 1));
        RhinoView view = OnRhino.Get(() => View("Top"));
        System.Drawing.Point edge = MouseMessages.Pixel(view, new Point3d(4, 0, 0));
        MouseMessages.Drag(view, edge, edge);
        Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray()), Is.EqualTo(new[] { slab }));
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc, View("Top").ActiveViewport)), Has.Length.EqualTo(8));
    }

    [Test]
    public void SlabsLookRight()
    {
        string? folder = System.Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        void Save(string name, string view, string mode) => OnRhino.Do(() =>
        {
            using System.Drawing.Bitmap picture = View(view).CaptureToBitmap(
                new System.Drawing.Size(1200, 800), DisplayModeDescription.FindByName(mode));
            picture.Save(Path.Combine(folder!, name + ".png"));
        });
        AddLevel(3);
        Type("_-Wall _Style Outside_wall_350_mm 0,0 6,0 6,4 0,4 0,0 _Enter _Enter");
        Door(1.5, 4);
        Guid slab = Slab(-0.175, -0.175, 6.175, 4.175, "_Elevation 2.99");
        Guid curve = Square(3.5, 1, 5, 3);
        Area("SlabSubtract", slab, curve);
        OnRhino.Do(() => Doc.Objects.Delete(curve, true));
        Slab(-0.175, -0.175, 6.175, 4.175);
        Line(-1, 1.5, 7, 1.5, 3, 6, "A");
        BoundingBox all = new(-1, -1, -0.5, 7, 5, 3.2);
        Show("Perspective", all);
        Save("slab-shaded", "Perspective", "Shaded");
        Select(slab);
        Save("slab-selected", "Perspective", "Shaded");
        Select();
        Section(Ids(ObjectKind.Section)[0], p => p.ToggleLive());
        Save("slab-live-3d", "Perspective", "Shaded");
        OnRhino.Do(() => SectionViews.Set(Doc, View("Front").ActiveViewport, Models.Find(Doc)!.Get(Ids(ObjectKind.Section)[0])!));
        Show("Front", new BoundingBox(-0.6, 1, 2.2, 1.6, 2, 3.2));
        Save("slab-live-detail", "Front", "Wireframe");
        Show("Front", all);
        Save("slab-live", "Front", "Shaded");
        // The panel selected the section line, and the drawing lies on the plane of the active view.
        Select();
        Activate("Top");
        SectionOf("A", 12, 0);
        SavePicture("slab-section-drawing.png", new BoundingBox(12, -1, 0, 20, 3.5, 0), 1800, 1000);
        Plan(-1, -1, 8, 6, 12, 8);
        SavePicture("slab-plan-drawing.png", new BoundingBox(12, 7, 0, 21, 15, 0), 1500, 1300);
        UI.SettingsForm window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(slab)!;
            window = UI.SettingsForm.Open(Doc, ObjectKind.Slab, known.Record.Settings(), true)!;
            window.Settings.Show(Doc, [UI.SettingField.WithSizes(ObjectKind.Slab, known.Record.Settings(), known.Sizes, Doc)]);
        });
        Thread.Sleep(1000);
        OnRhino.Do(() =>
        {
            SavePanel(window, Path.Combine(folder!, "slab-properties.png"));
            window.Close();
        });
    }
}
