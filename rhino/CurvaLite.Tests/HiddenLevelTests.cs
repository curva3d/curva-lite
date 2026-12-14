using System.Runtime.InteropServices;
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
        Type("_-Levels");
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
        Core.Band[] Bands() => OnRhino.Get(() => LevelViews.Bands(Doc, View("Front").ActiveViewport) ?? []);
        Type("Floor 1", r => r.Height = "2");
        Assert.That(Bands(), Is.EqualTo(new[] { new Core.Band(null, 2), new Core.Band(5, null) }));
        Type("_Undo");
        Assert.That(Bands(), Is.EqualTo(new[] { new Core.Band(null, 3), new Core.Band(6, null) }));
        On("Floor 2", (p, _) => p.Delete());
        Assert.That(Bands(), Is.Empty);
        Type("_Undo");
        Assert.That(Visible(), Does.StartWith("1").And.Contain("-").And.EndWith("3"));
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, true));
        OnRhino.WaitUntilIdle();
        Assert.That(Bands(), Is.EqualTo(new[] { new Core.Band(null, 3000), new Core.Band(6000, null) }));
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Meters, false));
        OnRhino.WaitUntilIdle();
        Assert.That(Bands(), Is.EqualTo(new[] { new Core.Band(null, 3000), new Core.Band(6000, null) }));
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr keys, IntPtr place);

    /// <summary>What a click on the left edge of a box at x selects.</summary>
    private static Guid[] Click(double x, double z)
    {
        (IntPtr window, int place) = OnRhino.Get(() =>
        {
            RhinoView view = View("Front");
            Doc.Objects.UnselectAll();
            view.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, -0.5, 12, 2, 9.5));
            view.Redraw();
            Point2d at = view.ActiveViewport.WorldToClient(new Point3d(x, 0, z));
            return (view.Handle, ((int)Math.Round(at.Y) << 16) | (int)Math.Round(at.X));
        });
        foreach ((uint message, int keys) in new[] { (0x200u, 0), (0x201u, 1), (0x202u, 0) })
        {
            OnRhino.Do(() => PostMessage(window, message, keys, place));
            Thread.Sleep(150);
        }
        Thread.Sleep(300);
        OnRhino.WaitUntilIdle();
        return OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray());
    }

    [Test]
    public void WhatIsLeftOfAnObjectCanBeClicked()
    {
        Guid tall = AddBox(5, 0, 9);
        Show("Floor 2", false);
        Assert.That((Click(5, 1.6), Click(5, 7.6)), Is.EqualTo((new[] { tall }, new[] { tall })));
    }

    [Test]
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
        double all = Measure();
        Show("Floor 2", false);
        double hidden = Measure();
        TestContext.Out.WriteLine($"A shaded 1600 x 900 picture of 1050 boxes: {all:0.0} ms, with a hidden level {hidden:0.0} ms");
        Assert.That(hidden, Is.LessThan(all + 50));
    }
}
