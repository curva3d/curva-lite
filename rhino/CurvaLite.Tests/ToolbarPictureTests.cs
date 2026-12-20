using System.Drawing;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.UI;

namespace CurvaLite.Tests;

/// <summary>Pictures of the icons, the toolbars and the insert window.</summary>
public sealed class ToolbarPictureTests : PicturesTest
{
    private static readonly Color Light = Color.FromArgb(240, 240, 240);
    private static readonly Color Dark = Color.FromArgb(45, 45, 45);

    [Test]
    public void EachIconAtEachSize()
    {
        ToolbarPlan.Macro[] macros = [.. ToolbarPlan.Saved.Macros.Values];
        OnRhino.Do(() =>
        {
            const int wide = 620, high = 40, columns = 2;
            int rows = (macros.Length + 1) / columns;
            using Bitmap picture = new(wide * columns, high * rows);
            using Graphics g = Graphics.FromImage(picture);
            using Font font = new("Segoe UI", 9);
            for (int i = 0; i < macros.Length; i++)
            {
                (int x, int y) = (i / rows * wide, i % rows * high);
                g.FillRectangle(Brushes.White, x, y, wide, high);
                g.DrawString(macros[i].Name, font, Brushes.Black, x + 8, y + 10);
                foreach ((Color back, string svg, int at) in new[] { (Light, macros[i].Light.ToString(), 240), (Dark, macros[i].Dark.ToString(), 430) })
                {
                    using SolidBrush brush = new(back);
                    g.FillRectangle(brush, x + at, y, 180, high);
                    int next = x + at + 15;
                    foreach (int size in new[] { 16, 24, 32 })
                    {
                        Icon(g, svg, next, y + ((high - size) / 2), size);
                        next += size + 20;
                    }
                }
            }
            picture.Save(Path.Combine(Folder, "icons.png"));
        });
    }

    [Test]
    public void TheWholeToolbarWithItsRows() => OnRhino.Do(() =>
    {
        ToolbarPlan plan = ToolbarPlan.Saved;
        string[] bars = [.. plan.Tabs, .. plan.Bars.Keys.Except(plan.Tabs)];
        using Bitmap picture = new(1320, bars.Length * 44);
        using Graphics g = Graphics.FromImage(picture);
        using Font font = new("Segoe UI", 9);
        for (int i = 0; i < bars.Length; i++)
        {
            ToolbarPlan.Button[] buttons = [.. plan.Buttons.Where(b => b.Bar == bars[i])];
            foreach ((Color back, Brush text, int x, bool isDark) in new[] { (Light, Brushes.Black, 0, false), (Dark, Brushes.White, 660, true) })
            {
                using SolidBrush brush = new(back);
                g.FillRectangle(brush, x, i * 44, 660, 44);
                g.DrawString((plan.Tabs.Contains(bars[i]) ? "Tab: " : "Row: ") + plan.Bars[bars[i]], font, text, x + 8, (i * 44) + 12);
                for (int j = 0; j < buttons.Length; j++)
                {
                    Icon(g, (isDark ? buttons[j].Left.Dark : buttons[j].Left.Light).ToString(), x + 160 + (j * 40), (i * 44) + 10, 24);
                }
            }
        }
        picture.Save(Path.Combine(Folder, "toolbar.png"));
    });

    private static void Icon(Graphics g, string svg, int x, int y, int size)
    {
        using Bitmap icon = DrawingUtilities.BitmapFromSvg(svg, size, size);
        g.DrawImage(icon, new Rectangle(x, y, size, size));
    }

    [TestCase("Slab")]
    [TestCase("Wall")]
    [TestCase("Door")]
    [TestCase("Stair")]
    [TestCase("Space")]
    public void TheInsertWindow(string name)
    {
        // Before the window opens: without a folder the test ends here.
        string file = Path.Combine(Folder, $"insert-{name.ToLowerInvariant()}.png");
        // As the user sees it, so while the command runs.
        string command = name == "Slab" ? "_FloorSlab" : $"_{name}";
        RhinoApp.InvokeOnUiThread(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, command, true));
        Thread.Sleep(3000);
        try
        {
            OnRhino.Now(() =>
            {
                Assert.That(InsertWindow.Current!.View.Ways is null, Is.EqualTo(MakingWay.Of(Enum.Parse<ObjectKind>(name)).Length == 0));
                SettingsForm window = Eto.Forms.Application.Instance.Windows.OfType<SettingsForm>().Single(f => f.Visible);
                Draw(window.Content.ControlObject, file);
                return 0;
            });
        }
        finally
        {
            OnRhino.StopCommand();
        }
        // The contents have no background of their own, and white text would not show.
        using MemoryStream saved = new(System.IO.File.ReadAllBytes(file));
        using Bitmap contents = new(saved);
        using Bitmap picture = new(contents.Width, contents.Height);
        using Graphics g = Graphics.FromImage(picture);
        g.Clear(Rhino.Runtime.HostUtils.RunningInDarkMode ? Dark : Light);
        g.DrawImage(contents, new Rectangle(Point.Empty, contents.Size));
        picture.Save(file);
    }
}
