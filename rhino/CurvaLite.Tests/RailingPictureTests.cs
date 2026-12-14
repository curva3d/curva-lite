using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of railings, to look at.</summary>
public sealed class RailingPictureTests : RailingsTest
{
    [Test]
    public void RailingsLookRight()
    {
        _ = Folder;
        AddLevel(3);
        Railing(Corner);
        Bars("0,5 3,5 3,7");
        Railing("0,10 2,10,1 4,10,1 5,12,1");
        Bars("0,15 2,15,1 4,15,1 5,17,1");
        (string Name, BoundingBox Box)[] places =
        [
            ("balusters", new(0, 0, 0, 3, 2, 1)), ("bars", new(0, 5, 0, 3, 7, 1)),
            ("slope-balusters", new(0, 10, 0, 5, 12, 2)), ("slope-bars", new(0, 15, 0, 5, 17, 2)),
            ("corner-balusters", new(2.8, -0.1, 0.8, 3.1, 0.2, 1)), ("corner-bars", new(2.8, 4.9, 0.8, 3.1, 5.2, 1)),
        ];
        Select();
        foreach ((string name, BoundingBox box) in places)
        {
            Show("Perspective", box);
            Save($"railing-3d-{name}", "Perspective", "Shaded");
        }
        Show("Front", new(0, 10, 0, 5, 12, 2));
        Activate("Top");
        Show("Top", new(-0.5, -0.5, 0, 5.5, 2.5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Save("railing-plan-view-under-cut", "Top", "Wireframe");
        Show("Top", new(-0.5, 9.5, 0, 5.5, 12.5, 1));
        Save("railing-plan-view-slope-through-cut", "Top", "Wireframe");
        On("Floor 1", (p, _) => p.ToggleCut());
        Plan(-1, -1, 6, 18, 20, 0);
        SavePicture("railings-plan-drawing.png", new BoundingBox(19.5, -1, 0, 27.5, 19.5, 0), 1200, 2800);
        OnPaper("railings-plan-drawing-on-paper-1-50.png", new BoundingBox(20, 9, 0, 27, 15, 0));
        Line(-1, 0, 4, 0, 1, 3, "A");
        SectionOf("A", 30, 0);
        Line(1.5, 4, 1.5, 8, 6, 5, "B");
        SectionOf("B", 30, 5);
        SavePicture("railing-section-along.png", new BoundingBox(29.5, -1, 0, 35.5, 2, 0), 1800, 900);
        SavePicture("railing-section-across.png", new BoundingBox(29.5, 4, 0, 35.5, 7, 0), 1800, 900);
        OnPaper("railing-sections-on-paper-1-50.png", new BoundingBox(29, -1, 0, 36, 7, 0));
        Section(Ids(ObjectKind.Section)[0], p => p.Set());
        Save("railing-live-section", OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name), "Shaded");
    }

    [Test]
    public void ThePanelTheWindowOfStylesAndThePreviewLookRight()
    {
        _ = Folder;
        Guid made = Railing(Corner);
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(made)!;
            SettingsForm panel = SettingsForm.Open(Doc, ObjectKind.Railing, known.Record.Settings(), true)!;
            panel.Settings.Show(Doc, [SettingField.WithSizes(ObjectKind.Railing, known.Record.Settings(), known.Sizes, Doc)]);
            window = panel;
        });
        Picture(window, "railing-properties.png");
        foreach (string style in new[] { BalusterStyle, BarStyle })
        {
            OnRhino.Do(() =>
            {
                using PreviewConduit preview = new(Doc);
                RailingsDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.Railing));
                dialog.Select(style);
                Control content = dialog.Content;
                dialog.Content = null;
                window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(640, 400), ShowActivated = false, Title = dialog.Title };
                window.Show();
            });
            Picture(window, $"railing-styles-{(style == BarStyle ? "bars" : "balusters")}.png");
        }
        Show("Perspective", new(0, 0, 0, 3, 2, 1));
        OnRhino.Do(() =>
        {
            Doc.Objects.Hide(made, true);
            using PreviewConduit preview = new(Doc);
            preview.Show(Edits.AddRailing(Guid.NewGuid(), [[0, 0, 0], [3, 0, 0], [3, 2, 0]], SettingField.Starting(ObjectKind.Railing)));
            Save("railing-preview", "Perspective", "Shaded");
        });
    }
}
