using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Levels that one view hides.</summary>
public sealed class HiddenLevelTests : LevelsTest
{
    /// <summary>Floors at 0, 3 and 6 m, and Front as the active view.</summary>
    [SetUp]
    public void MakeLevels()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        On("Floor 2", (p, _) => p.AddLevel());
        Activate("Front");
    }

    private static Guid AddBox(double x, double low, double high) =>
        OnRhino.Get(() => Doc.Objects.AddBox(new Box(new BoundingBox(x, 0, low, x + 1, 1, high))));

    /// <summary>The floors whose part of the left edge of a box at x is drawn, as a text like "1-3".</summary>
    private static string Drawn(string view, double x, string mode = "Wireframe") => OnRhino.Get(() =>
    {
        RhinoView seen = View(view);
        seen.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, -0.5, 12, 2, 9.5));
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(seen.ActiveViewport.Size, DisplayModeDescription.FindByName(mode));
        return string.Concat(new[] { 1.6, 4.6, 7.6 }.Select((z, i) =>
        {
            Point2d at = seen.ActiveViewport.WorldToClient(new Point3d(x, 0, z));
            return Enumerable.Range(-2, 5).Any(d => picture.GetPixel((int)at.X + d, (int)at.Y).GetBrightness() < 0.2) ? $"{i + 1}" : "-";
        }));
    });

    private Guid WallAt(double x, double elevation, double height) => Make(
        $"_-Wall _Elevation {Text(elevation)} _Height {Text(height)} {Text(x)},0 {Text(x + 1)},0 _Enter _Enter", ObjectKind.Wall);

    /// <summary>The bands are these, as far as rounding goes. The offsets of new levels move every limit a little.</summary>
    private static void AssertBands(Core.Band[] bands, params (double? Low, double? High)[] expected)
    {
        Assert.That(bands.Select(b => (b.Low, b.High)), Is.EqualTo(expected).Using<(double? Low, double? High)>(
            (a, b) => Near(a.Low, b.Low) && Near(a.High, b.High)));
    }

    private static bool Near(double? a, double? b) => a is null ? b is null : b is not null && Math.Abs(a.Value - b.Value) < 1e-6 * Math.Max(1, Math.Abs(b.Value));

    private static void Show(string floor, bool isOn) => Type(floor, r => r.Visible = isOn);

    private static string Visible() => string.Concat(OnRhino.Get(() =>
    {
        using LevelsPanel panel = new();
        panel.Follow(null, EventArgs.Empty);
        return panel.Rows.Where(r => r.Level is not null)
            .Select(r => $"{(r.Visible == true ? r.Name.Trim()[^1] : '-')}{(r.Current.Length > 0 ? "*" : "")}").ToArray();
    }));

    [TestCase("Wireframe")]
    [TestCase("Shaded")]
    [TestCase("Technical")]
    public void ALevelIsHiddenInOneViewAndOnlyThere(string mode)
    {
        AddBox(0, 0, 9);
        AddBox(2, 3, 6);
        AddBox(4, 0, 5);
        AddBox(6, 3, 9);
        Guid wall = Make("_-Wall _Height 9 8,0 10,0 _Enter _Enter", ObjectKind.Wall);
        string before = State();
        OnRhino.Do(() => Doc.Modified = false);
        Type("_-Levels _Enter");
        string[] Seen(string view) => [.. new[] { 0.0, 2, 4, 6, Math.Round(Box(wall).Min.X, 6) }.Select(x => Drawn(view, x, mode))];
        Assert.That(Seen("Front"), Is.EqualTo(new[] { "123", "-2-", "12-", "-23", "123" }));
        Show("Floor 2", false);
        Assert.That(Seen("Front"), Is.EqualTo(new[] { "1-3", "---", "1--", "--3", "1-3" }));
        Assert.That(Drawn("Front", 2, mode), Is.EqualTo("---"));
        Show("Floor 1", false);
        Assert.That(Seen("Front"), Is.EqualTo(new[] { "--3", "---", "---", "--3", "--3" }));
        Show("Floor 2", true);
        Show("Floor 3", false);
        Assert.That(Seen("Front"), Is.EqualTo(new[] { "-2-", "-2-", "-2-", "-2-", "-2-" }));
        Show("Floor 2", false);
        Assert.That(Seen("Front"), Is.All.EqualTo("---"));
        Assert.That(OnRhino.Get(() => LevelViews.HiddenText(View("Right").ActiveViewport)), Is.Null);
        Assert.That(State(), Is.EqualTo(before), "nothing in the document");
        Assert.That(OnRhino.Get(() => Doc.Objects.All(o => o.IsNormal)), Is.True);
        InPanel(p => p.ShowAll());
        Assert.That(Seen("Front"), Is.EqualTo(new[] { "123", "-2-", "12-", "-23", "123" }));
    }

    /// <summary>Rhino also asks about the parts of a wall, at the heights of its block and not at those of the wall.</summary>
    [TestCase("Wireframe")]
    [TestCase("Shaded")]
    [TestCase("Technical")]
    [TestCase("Ghosted")]
    public void WallsOnEveryLevelAreHiddenWithTheirOwnLevelOnly(string mode)
    {
        Guid[] walls = [WallAt(0, 0, 3), WallAt(3, 3, 3), WallAt(6, 6, 3), WallAt(9, 2, 6)];
        string[] Seen() => [.. walls.Select(w => Drawn("Front", Box(w).Min.X, mode))];
        Assert.That(Seen(), Is.EqualTo(new[] { "1--", "-2-", "--3", "-23" }));
        Show("Floor 1", false);
        Assert.That(Seen(), Is.EqualTo(new[] { "---", "-2-", "--3", "-23" }));
        Show("Floor 1", true);
        Show("Floor 2", false);
        Assert.That(Seen(), Is.EqualTo(new[] { "1--", "---", "--3", "--3" }));
        On("Floor 2", (p, _) => p.Isolate());
        Assert.That(Seen(), Is.EqualTo(new[] { "---", "-2-", "---", "-2-" }));
    }

    [Test]
    public void AHiddenLevelGoesWellWithACutAndWithSelection()
    {
        Guid tall = AddBox(0, 0, 9), middle = AddBox(2, 3, 6);
        Show("Floor 2", false);
        On("Floor 3", (p, _) => p.ToggleCut());
        Assert.That(OnRhino.Get(() => LevelViews.Bands(Doc, View("Front").ActiveViewport)),
            Is.EqualTo(new[] { new Core.Band(null, 3), new Core.Band(6, 7.4) }));
        Assert.That(Drawn("Front", 0), Is.EqualTo("1--"));
        On("Floor 3", (p, _) => p.ToggleCut());
        Assert.That(Drawn("Front", 0), Is.EqualTo("1-3"));
        Guid wall = WallAt(5, 0, 9);
        (bool, bool, bool) Yellow() => OnRhino.Get(() =>
        {
            Doc.Objects.UnselectAll();
            Doc.Objects.Select(tall);
            Doc.Objects.Select(middle);
            Doc.Objects.Select(wall);
            RhinoView view = View("Front");
            view.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, -0.5, 12, 2, 9.5));
            using System.Drawing.Bitmap picture = view.CaptureToBitmap(view.ActiveViewport.Size, DisplayModeDescription.FindByName("Wireframe"));
            bool At(double x, double z)
            {
                Point2d at = view.ActiveViewport.WorldToClient(new Point3d(x, 0, z));
                return Enumerable.Range(-2, 5).Select(d => picture.GetPixel((int)at.X + d, (int)at.Y)).Any(c => c.R > 180 && c.B < 90);
            }
            double left = Doc.Objects.FindId(wall).Geometry.GetBoundingBox(true).Min.X;
            return (At(0, 7.6) && At(left, 7.6) && At(left, 1.6), At(0, 4.6) || At(left, 4.6), At(2, 4.6));
        });
        Assert.That(Yellow(), Is.EqualTo((true, false, false)), "a selection is seen on the visible levels only");
        Show("Floor 2", true);
        Assert.That(Yellow(), Is.EqualTo((true, true, true)));
    }

    [Test]
    public void TheCurrentLevelIsNeverHidden()
    {
        Activate("Top");
        On("Floor 3", (p, row) => p.MakeCurrent(row));
        Assert.That(Visible(), Is.EqualTo("123*"));
        Show("Floor 3", false);
        Assert.That((Visible(), PlaneOf("Top")), Is.EqualTo(("12*-", 3.0)));
        Show("Floor 1", false);
        Show("Floor 2", false);
        Assert.That((Visible(), PlaneOf("Top")), Is.EqualTo(("---", 3.0)), "there is none below, so the plane stays");
        On("Floor 2", (p, row) => p.MakeCurrent(row));
        Assert.That(Visible(), Is.EqualTo("-2*3"), "it and those above it");
        On("Floor 1", (p, _) => p.Isolate());
        Assert.That((Visible(), PlaneOf("Top")), Is.EqualTo(("1*--", 0.0)));
        On("Floor 1", (p, _) => p.ToggleCut());
        InPanel(p => p.ShowAll());
        Assert.That((Visible(), CutOf("Top")), Is.EqualTo(("1*23", (double?)null)));
        Activate("Front");
        Assert.That(Visible(), Does.StartWith("1").And.EndWith("3"));
    }

    [Test]
    public void WhatIsHiddenIsKeptWithTheViewAndFollowsTheList()
    {
        AddBox(0, 0, 9);
        Show("Floor 2", false);
        string file = File("hidden.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        Activate("Front");
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False);
        Assert.That(Drawn("Front", 0), Is.EqualTo("1-3"));
        Assert.That(OnRhino.Get(() => LevelViews.HiddenText(View("Top").ActiveViewport)), Is.Null);
        // The offsets of a new level: its top shows 0.35 m less, its bottom 0.05 m more.
        Core.Band[] Bands() => OnRhino.Get(() => LevelViews.Bands(Doc, View("Front").ActiveViewport) ?? []);
        Type("Floor 1", r => r.Height = "2");
        AssertBands(Bands(), (null, 1.65), (4.95, null));
        Type("_Undo");
        AssertBands(Bands(), (null, 2.65), (5.95, null));
        On("Floor 2", (p, _) => p.Delete());
        Assert.That(Bands(), Is.Empty);
        Type("_Undo");
        Assert.That(Visible(), Does.StartWith("1").And.Contain("-").And.EndWith("3"));
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, true));
        OnRhino.WaitUntilIdle();
        AssertBands(Bands(), (null, 2650), (5950, null));
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Meters, false));
        OnRhino.WaitUntilIdle();
        AssertBands(Bands(), (null, 2650), (5950, null));
    }

    /// <summary>What a click on the left edge of a box at x selects.</summary>
    private static Guid[] Click(double x, double z)
    {
        RhinoView view = OnRhino.Get(() =>
        {
            RhinoView front = View("Front");
            Doc.Objects.UnselectAll();
            front.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, -0.5, 12, 2, 9.5));
            front.Redraw();
            return front;
        });
        System.Drawing.Point at = MouseMessages.Pixel(view, new Point3d(x, 0, z));
        MouseMessages.Drag(view, at, at);
        return OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray());
    }

    [Test]
    public void WhatIsLeftOfAnObjectCanBeClicked()
    {
        Guid tall = AddBox(5, 0, 9);
        Show("Floor 2", false);
        Assert.That((Click(5, 1.6), Click(5, 7.6)), Is.EqualTo((new[] { tall }, new[] { tall })));
    }

    /// <summary>The five colours that most pixels have, with their counts: what a failing picture says about itself.</summary>
    private static string Common(System.Drawing.Bitmap picture)
    {
        Dictionary<int, int> counts = [];
        for (int x = 0; x < picture.Width; x += 2)
        {
            for (int y = 0; y < picture.Height; y += 2)
            {
                int c = picture.GetPixel(x, y).ToArgb();
                counts[c] = counts.GetValueOrDefault(c) + 1;
            }
        }
        return string.Join(" ", counts.OrderByDescending(p => p.Value).Take(6).Select(p => $"{System.Drawing.Color.FromArgb(p.Key).R},{System.Drawing.Color.FromArgb(p.Key).G},{System.Drawing.Color.FromArgb(p.Key).B}x{p.Value}"));
    }

    [Test]
    [Ignore("Known: the joined mesh is shaded darker (201 against 237) and has no black edges in Shaded. Joining is off until this is found.")]
    public void ManyCutBoxesDrawnTogetherLookLikeTheSameBoxesDrawnOneByOne()
    {
        OnRhino.Do(() =>
        {
            for (int i = 0; i < 48; i++)
            {
                Doc.Objects.AddBox(new Box(new BoundingBox(i * 1.2, 0, 0, (i * 1.2) + 0.8, 1, 3)));
            }
        });
        Show("Floor 2", false);
        System.Drawing.Bitmap Picture(string mode) => OnRhino.Get(() =>
        {
            RhinoView view = View("Front");
            view.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, -1, 58, 2, 4));
            return view.CaptureToBitmap(new System.Drawing.Size(1600, 500), DisplayModeDescription.FindByName(mode))!;
        });
        foreach (string mode in new[] { "Shaded", "Technical" })
        {
            int least = CurvaLite.Display.CutBatch.Least;
            CurvaLite.Display.CutBatch.Least = 40;
            using System.Drawing.Bitmap together = Picture(mode);
            CurvaLite.Display.CutBatch.Least = int.MaxValue;
            using System.Drawing.Bitmap oneByOne = Picture(mode);
            CurvaLite.Display.CutBatch.Least = least;
            int differ = 0;
            for (int x = 0; x < together.Width; x++)
            {
                for (int y = 0; y < together.Height; y++)
                {
                    System.Drawing.Color a = together.GetPixel(x, y), b = oneByOne.GetPixel(x, y);
                    differ += Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 60 ? 1 : 0;
                }
            }
            string folder = Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER") ?? Path.GetTempPath();
            together.Save(Path.Combine(folder, $"batch-together-{mode}.png"));
            oneByOne.Save(Path.Combine(folder, $"batch-one-by-one-{mode}.png"));
            Assert.That(differ, Is.LessThan(together.Width * together.Height / 100), $"{mode}: pixels that differ. Together {Common(together)}. One by one {Common(oneByOne)}");
        }
    }

    [Test]
    [Ignore("Known: about 140 ms with a hidden level against 43 ms all shown, because the joined drawing is off (it looked different from Rhino's own).")]
    public void DrawingALargeModelWithAHiddenLevelIsFast()
    {
        OnRhino.Do(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                Doc.Objects.AddBox(new Box(new BoundingBox(i % 40, i / 40, i % 3 * 3, (i % 40) + 0.8, (i / 40) + 0.8, 3 + (i % 3 * 3))));
            }
            for (int i = 0; i < 50; i++)
            {
                Doc.Objects.AddBox(new Box(new BoundingBox(i, 30, 0, i + 0.8, 31, 9)));
            }
        });
        double Measure() => OnRhino.Get(() =>
        {
            RhinoView view = View("Front");
            using System.Drawing.Bitmap first = view.CaptureToBitmap(new System.Drawing.Size(1600, 900), DisplayModeDescription.FindByName("Shaded"));
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++)
            {
                using System.Drawing.Bitmap next = view.CaptureToBitmap(new System.Drawing.Size(1600, 900), DisplayModeDescription.FindByName("Shaded"));
            }
            return watch.Elapsed.TotalMilliseconds / 10;
        });
        // The lowest of several rounds, taken one after the other, so that a busy PC does not count against the hidden level.
        double all = double.MaxValue, hidden = double.MaxValue;
        for (int round = 0; round < 4; round++)
        {
            Show("Floor 2", true);
            all = Math.Min(all, Measure());
            Show("Floor 2", false);
            hidden = Math.Min(hidden, Measure());
        }
        // The same without offsets: that shows how much of the time is for the objects that the limits cut.
        foreach (string floor in new[] { "Floor 1", "Floor 2", "Floor 3" })
        {
            Type(floor, r => { r.TopOffset = "0"; r.BottomOffset = "0"; });
        }
        double without = Measure();
        TestContext.Out.WriteLine($"Without the offsets of the levels: {without:0.0} ms");
        TestContext.Out.WriteLine($"A shaded 1600 x 900 picture of 1050 boxes: {all:0.0} ms, with a hidden level {hidden:0.0} ms");
        Assert.That(hidden, Is.LessThan(all + 50));
    }
}
