using CurvaLite.UI;
using Eto.Drawing;
using Eto.Forms;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The pages of the Properties panel and the panels, when they are as narrow as Rhino makes them at first.</summary>
public sealed class NarrowPanelTests : GuidesTest
{
    /// <summary>What sticks out of a page, when it is this wide and not high enough.</summary>
    private static string[] Outside(Func<Control> make, int width, Action<Control>? fill = null, string? picture = null, Action? look = null) => OnRhino.Get(() =>
    {
        Control page = make();
        using Form window = new() { Content = page, ClientSize = new Size(width, 420), ShowActivated = false, ShowInTaskbar = false, Title = "Narrow" };
        window.Show();
        fill?.Invoke(page);
        for (int i = 0; i < 5; i++)
        {
            Application.Instance.RunIteration();
        }
        if (picture is not null && Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES") is { Length: > 0 } folder)
        {
            SavePanel(window, Path.Combine(folder, $"narrow-{picture}-{width}.png"));
        }
        look?.Invoke();
        float left = window.RectangleToScreen(new RectangleF(window.ClientSize)).Left;
        IEnumerable<Control> all = page is Container container ? container.Children : [];
        string[] outside = [.. all.Where(c => c.Visible && c.Loaded && c.Width > 0 && !IsInGrid(c)).Select(c => (c, box: c.RectangleToScreen(new RectangleF(c.Size))))
            .Where(c => c.box.Right > left + width + 1 || c.box.Left < left - 1).Select(c => $"{c.c.GetType().Name} {(c.c as TextControl)?.Text} {c.box.Left - left} to {c.box.Right - left}")];
        Assert.That(all.Count(c => c.Visible), Is.GreaterThan(1), "there is something on it");
        window.Content = null;
        return outside;
    });

    private static bool IsInGrid(Control control) => control.Parents.OfType<GridView>().Any();

    [Test]
    public void EveryPropertiesPageFits([Values(180, 250, 400)] int width)
    {
        Guid wall = Wall(0, 0, 8, 0);
        Guid slab = Slab(0, 0, 8, 5);
        Dictionary<ObjectKind, Guid> objects = new() { [ObjectKind.Wall] = wall, [ObjectKind.Slab] = slab, [ObjectKind.Door] = Door(2, 0), [ObjectKind.Stair] = Make("_-Stair 0,8 4,8 _Enter _Enter", ObjectKind.Stair) };
        Assert.Multiple((Action)(() =>
        {
            foreach (ObjectKind kind in Enum.GetValues<ObjectKind>().Where(k => k is not (ObjectKind.Table or ObjectKind.OwnProfile)))
            {
                SettingsPage? page = null;
                string[] outside = Outside(
                    () => (Control)(page = new SettingsPage(kind)).PageControl, width,
                    _ => page!.Show(Doc, objects.TryGetValue(kind, out Guid id) ? [id] : []), $"{kind}");
                Assert.That(outside, Is.Empty, kind.Words());
            }
        }));
    }

    [Test]
    public void EveryPanelFits([Values(180, 250, 400)] int width)
    {
        Wall(0, 0, 4, 0);
        Assert.Multiple((Action)(() =>
        {
            Assert.That(Outside(() => new LevelsPanel(), width, p => ((LevelsPanel)p).Follow(null, EventArgs.Empty), "levels"), Is.Empty, "Levels");
            Assert.That(Outside(() => new SectionsPanel(), width, p => ((SectionsPanel)p).Follow(null, EventArgs.Empty), "sections"), Is.Empty, "Sections");
            Assert.That(Outside(() => new TablesPanel(), width, p => ((TablesPanel)p).Follow(null, EventArgs.Empty), "tables"), Is.Empty, "Tables");
            Assert.That(Outside(() => new ConstraintsPageHost().Control, width), Is.Empty, "Constraints");
        }));
    }

    /// <summary>The lists of the panels were empty until the panel got another size, from 0.1.0 to 0.1.4.</summary>
    [Test]
    public void EveryListOfAPanelShowsItsColumnsAtOnce()
    {
        Wall(0, 0, 4, 0);
        (string Name, Func<Control> Make)[] panels =
            [("Levels", () => new LevelsPanel()), ("Sections", () => new SectionsPanel()), ("Tables", () => new TablesPanel()), ("Clashes", () => new Clashes.ClashesPanel())];
        Assert.Multiple((Action)(() =>
        {
            foreach ((string name, Func<Control> make) in panels)
            {
                Form window = null!;
                OnRhino.Do(() =>
                {
                    window = new Form { Content = make(), ClientSize = new Size(500, 520), ShowActivated = false, ShowInTaskbar = false, Title = name };
                    window.Show();
                });
                Thread.Sleep(800);
                int[] dark = OnRhino.Get(() =>
                {
                    int[] found = [.. ((Container)window.Content).Children.OfType<GridView>().Where(list => list.Columns.Count > 0).Select(list => DarkInHeader(window, list))];
                    window.Close();
                    return found;
                });
                Assert.That(dark, Is.Not.Empty.And.All.GreaterThan(20), $"dark dots in the heads of the lists of {name}");
            }
        }));
    }

    /// <summary>How many dark dots, which are letters, the picture of a list has in its head.</summary>
    private static int DarkInHeader(Form window, GridView list)
    {
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"curvalite-list-{Guid.NewGuid():N}.png");
        SavePanel(window, file);
        try
        {
            using System.Drawing.Bitmap picture = new(file);
            float scale = window.LogicalPixelSize;
            PointF at = list.PointToScreen(PointF.Empty) - window.Location;
            int found = 0;
            for (int x = (int)((at.X + 4) * scale); x < Math.Min(picture.Width, (at.X + list.Width - 4) * scale); x++)
            {
                for (int y = (int)((at.Y + 4) * scale); y < Math.Min(picture.Height, (at.Y + 20) * scale); y++)
                {
                    found += picture.GetPixel(x, y).GetBrightness() < 0.4 ? 1 : 0;
                }
            }
            return found;
        }
        finally
        {
            System.IO.File.Delete(file);
        }
    }

    [Test]
    public void TheInsertPanelFits([Values(180, 250, 400)] int width) => Assert.Multiple((Action)(() =>
    {
        Assert.That(Outside(() => new InsertPanel(), width, null, "insert-idle"), Is.Empty, "without a command");
        foreach (ObjectKind kind in new[] { ObjectKind.Wall, ObjectKind.Slab, ObjectKind.Space, ObjectKind.Window, ObjectKind.Stair, ObjectKind.Tag })
        {
            InsertView? view = null;
            Assert.That(Outside(() =>
            {
                InsertPanel panel = new();
                view = new InsertView(Doc, kind, SettingField.Starting(kind), SettingField.OfNew(kind), MakingWay.Of(kind));
                panel.Show(view);
                return panel;
            }, width, null, $"insert-{kind}", () => AssertWaysAreOnTop(kind, view!)), Is.Empty, kind.Words());
        }
    }));

    private static void AssertWaysAreOnTop(ObjectKind kind, InsertView view)
    {
        Assert.That(view.Ways?.Buttons.Count ?? 0, Is.EqualTo(MakingWay.Of(kind).Length));
        // Places and heights are each rounded to a pixel. The settings start with an empty edge that is wider.
        float below = view.Settings.PointToScreen(PointF.Empty).Y;
        foreach ((MakingWay way, ToggleButton button) in view.Ways?.Buttons ?? [])
        {
            Assert.That(button.Loaded && button.Height > 10, way.Name);
            Assert.That(button.PointToScreen(new PointF(0, button.Height)).Y, Is.LessThan(below + 2), way.Name);
        }
    }

    [Test]
    public void ANarrowPagePutsNamesAboveTheBoxes() => OnRhino.Do(() =>
    {
        SettingRows rows = new();
        TextBox box = new();
        Label name = rows.Add("Height", box);
        rows.Fit(250);
        Assert.That(((TableLayout)rows.Content).Rows, Has.Count.EqualTo(2));
        rows.Fit(400);
        Assert.That(((TableLayout)rows.Content).Rows, Has.Count.EqualTo(1));
        Assert.That(name.Text, Is.EqualTo("Height"));
    });

    [Test]
    public void TheConstraintsPageKeepsItsBoxesHoweverOftenRhinoAsksForIt() => OnRhino.Do(() =>
    {
        ConstraintsPage page = new();
        object first = page.PageControl;
        Assert.That(page.PageControl, Is.SameAs(first));
        Assert.That(((Container)first).Children, Does.Contain(page.Box));
    });

    /// <summary>The page about guides, which is no control itself.</summary>
    private sealed class ConstraintsPageHost
    {
        public Control Control { get; } = (Control)new ConstraintsPage().PageControl;
    }
}
