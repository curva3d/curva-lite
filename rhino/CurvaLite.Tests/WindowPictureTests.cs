using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of windows, to look at.</summary>
public sealed class WindowPictureTests : WindowsTest
{
    [Test]
    public void WindowsLookRight()
    {
        _ = Folder;
        Edit(
            Edits.AddStyle(Starting(TwoLeaves) with { Name = "Tilt", Leaves = ["tilt"] }, ObjectKind.Window),
            Edits.AddStyle(Starting(TwoLeaves) with { Name = "Three", Leaves = ["side_start", "fixed", "side_end"], Width = 2.4 }, ObjectKind.Window),
            Edits.AddStyle(Starting(OneLeaf) with { Name = "Bars", LeafDepth = 0.1, GlassThickness = 0.024, BarRows = 2, BarColumns = 1 }, ObjectKind.Window));
        Type("_-Wall _Style Outside_wall_350_mm 0,0 14,0 _Enter _Enter");
        (string Style, double X)[] all = [("One_leaf", 1), ("Two_leaves", 3), ("Fixed_pane", 5), ("Tilt", 7), ("Three", 9.5), ("Bars", 12)];
        foreach ((string style, double x) in all)
        {
            Window(x, 0, $"_Style={style}");
        }
        Show("Perspective", new BoundingBox(0, -1, 0, 6, 1, 2.7));
        Save("windows-3d", "Perspective", "Shaded");
        Show("Perspective", new BoundingBox(0.2, -0.4, 0.6, 1.8, 0.4, 2.4));
        Save("window-one-leaf-3d", "Perspective", "Shaded");
        Show("Top", new BoundingBox(0, -1, 0, 14, 1.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Save("windows-plan-view", "Top", "Wireframe");
        Show("Top", new BoundingBox(0.2, -0.5, 0, 1.8, 1, 1));
        Save("window-one-leaf-plan-view", "Top", "Wireframe");
        On("Floor 1", (p, _) => p.ToggleCut());
        Plan(0, -1, 14, 2, 20, 0);
        SavePicture("windows-plan-drawing.png", new BoundingBox(20, -0.5, 0, 34, 3, 0), 2400, 600);
        SavePicture("window-plan-drawing-detail.png", new BoundingBox(20.2, 0.6, 0, 21.8, 2.1, 0), 1600, 1500);
        Line(1, -1, 1, 1.5, 4, 0, "A");
        SectionOf("A", 20, 10);
        SavePicture("window-section-drawing.png", new BoundingBox(19.8, 9.8, 0, 22.8, 13, 0), 1500, 1600);
        SavePicture("window-section-drawing-sill.png", new BoundingBox(21.1, 10.75, 0, 21.9, 11.15, 0), 1600, 800);
        Line(-1, 0, 15, 0, 5, 3, "B");
        SectionOf("B", 20, 5);
        SavePicture("windows-long-section-drawing.png", new BoundingBox(20, 4.8, 0, 36, 8, 0), 2400, 480);
    }

    [Test]
    public void TheFourWaysLookRight()
    {
        _ = Folder;
        Wall(0, 0, 8, 0);
        for (int i = 0; i < 4; i++)
        {
            Window(1 + (2 * i), 0, $"_FirstLeaf={(Ways[i].Hinge == "start" ? "_Start" : "_End")}", Ways[i].Out);
        }
        Plan(0, -2, 8, 2, 12, 0);
        SavePicture("windows-four-ways-plan-drawing.png", new BoundingBox(11.5, 0.5, 0, 20.5, 3.5, 0), 1800, 600);
    }

    [Test]
    public void ThePanelAndTheWindowOfStylesLookRight()
    {
        _ = Folder;
        Wall(0, 0, 4, 0);
        Guid made = Window(2, 0);
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(made)!;
            SettingsForm panel = SettingsForm.Open(Doc, ObjectKind.Window, known.Record.Settings(), true)!;
            panel.Settings.Show(Doc, [known.Record.Settings()]);
            window = panel;
        });
        Picture(window, "window-properties.png");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            WindowsDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.Window));
            dialog.Select(TwoLeaves);
            dialog.Type("bar_rows", "1");
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(760, 720), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, "window-styles.png");
    }
}
