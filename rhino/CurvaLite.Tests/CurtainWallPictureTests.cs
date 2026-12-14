using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of curtain walls, to look at.</summary>
public sealed class CurtainWallPictureTests : CurtainWallsTest
{
    [Test]
    public void CurtainWallsLookRight()
    {
        _ = Folder;
        AddLevel(3);
        Curtain("0,0", "6,0", "_Height=6");
        Curtain("6,0", "6,4", "_Height=6");
        Curtain("0,20", "6,20", "_Style=Glass_with_spandrels _Height=6");
        Curtain("0,40", "6,40", "_Height=7");
        Select();
        foreach ((string name, BoundingBox box) in new (string, BoundingBox)[]
        {
            ("corner-of-two", new(0, 0, 0, 6, 4, 6)), ("spandrels", new(0, 20, 0, 6, 20.2, 6)), ("glass-low-top-storey", new(0, 40, 0, 6, 40.2, 7)),
            ("corner-post", new(5.6, -0.2, 2.7, 6.2, 0.4, 3.3)), ("crossing", new(1.3, 39.8, 2.8, 1.7, 40.2, 3.2)),
        })
        {
            Show("Perspective", box);
            Save($"curtain-wall-3d-{name}", "Perspective", "Shaded");
        }
        Show("Front", new(0, 20, 0, 6, 20.2, 6));
        Save("curtain-wall-front", "Front", "Shaded");
        Activate("Top");
        Show("Top", new(4.2, -0.4, 0, 6.4, 1.2, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Save("curtain-wall-plan-view", "Top", "Wireframe");
        On("Floor 1", (p, _) => p.ToggleCut());
        Plan(-1, -1, 7, 5, 20, 0);
        SavePicture("curtain-wall-plan-drawing.png", new BoundingBox(19.5, -1, 0, 28.5, 6.5, 0), 1800, 1500);
        SavePicture("curtain-wall-plan-drawing-corner.png", new BoundingBox(26, 0.5, 0, 27.5, 1.75, 0), 1800, 1500);
        OnPaper("curtain-wall-plan-on-paper-1-50.png", new BoundingBox(20, 0, 0, 28, 6, 0));
        Line(3.7, 19, 3.7, 22, 7, 20, "A");
        SectionOf("A", 30, 0);
        Line(-1, 18, 7, 18, 3, 25, "B");
        SectionOf("B", 30, 10);
        SavePicture("curtain-wall-section-across.png", new BoundingBox(29, -1, 0, 34, 7.5, 0), 1100, 1800);
        SavePicture("curtain-wall-section-along.png", new BoundingBox(29, 9, 0, 39, 17.5, 0), 1800, 1500);
        Section(Ids(ObjectKind.Section)[0], p => p.Set());
        Save("curtain-wall-live-section", OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name), "Shaded");
    }

    [Test]
    public void ThePanelTheWindowOfStylesAndThePreviewLookRight()
    {
        _ = Folder;
        Guid made = Curtain("0,0", "6,0");
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(made)!;
            SettingsForm panel = SettingsForm.Open(Doc, ObjectKind.CurtainWall, known.Record.Settings(), true)!;
            panel.Settings.Show(Doc, [SettingField.WithSizes(ObjectKind.CurtainWall, known.Record.Settings(), known.Sizes, Doc)]);
            window = panel;
        });
        Picture(window, "curtain-wall-properties.png");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            CurtainWallsDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.CurtainWall));
            dialog.Select(Spandrels);
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(640, 520), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, "curtain-wall-styles.png");
        foreach ((string name, double length, double height) in new[] { ("small", 6.0, 3.0), ("large", 30, 12) })
        {
            Show("Perspective", new(0, 0, 0, length, 0.2, height));
            OnRhino.Do(() =>
            {
                Doc.Objects.Hide(made, true);
                using PreviewConduit preview = new(Doc);
                System.Text.Json.Nodes.JsonObject settings = SettingField.Starting(ObjectKind.CurtainWall);
                settings["height"] = height;
                preview.Show(Edits.AddWall(Guid.NewGuid(), [0, 0], [length, 0], settings, ObjectKind.CurtainWall));
                Save($"curtain-wall-preview-{name}", "Perspective", "Shaded");
            });
        }
    }
}
