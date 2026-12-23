using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of stairs, to look at.</summary>
public sealed class StairPictureTests : StairsTest
{
    [Test]
    public void StairsLookRight()
    {
        _ = Folder;
        AddLevel(3);
        BoundingBox[] places = [new(-0.5, -1, 0, 4.5, 1, 3), new(-0.5, 3, 0, 4, 6.5, 3), new(-0.5, 9, 0, 4, 13, 3)];
        Make($"_-Stair {Calculated} 0,0 9,0 _Enter", ObjectKind.Stair);
        Make($"_-Stair {Calculated} 0,4 2.5,4 2.5,15 _Enter", ObjectKind.Stair);
        Make($"_-Stair {Calculated} 0,10 2,10 2,11.5 -9,11.5 _Enter", ObjectKind.Stair);
        string[] names = ["one", "two", "three"];
        for (int i = 0; i < 3; i++)
        {
            Show("Perspective", places[i]);
            Save($"stair-3d-{names[i]}-flights", "Perspective", "Shaded");
        }
        Activate("Top");
        On("Floor 1", (p, _) => p.ToggleCut());
        for (int i = 0; i < 3; i++)
        {
            Show("Top", places[i]);
            Save($"stair-plan-view-{names[i]}-flights", "Top", "Wireframe");
        }
        On("Floor 1", (p, _) => p.ToggleCut());
        Plan(-1, -1, 5, 14, 20, 0);
        SavePicture("stairs-plan-drawing.png", new BoundingBox(19.5, -1, 0, 26.5, 15.5, 0), 1200, 2400);
        SavePicture("stair-plan-drawing-two-flights.png", new BoundingBox(20.5, 4, 0, 25, 7.5, 0), 1800, 1400);
        OnPaper("stairs-plan-drawing-on-paper-1-50.png", new BoundingBox(20, 0, 0, 26, 5, 0));
        Make("_-FloorSlab _Elevation 3 -1,3 5,8 _Enter", ObjectKind.Slab);
        Select();
        Type($"_-SlabSubtractStair _SelID {Ids(ObjectKind.Slab).Single()} _SelID {Ids(ObjectKind.Stair).Single(s => Points(s)[0].Y == 4)} 2");
        AssertRight();
        Show("Perspective", places[1]);
        Save("stair-hole-in-slab-3d", "Perspective", "Shaded");
        Line(-1, 4, 5, 4, 2, 9, "A");
        SectionOf("A", 30, 0);
        SavePicture("stair-section-drawing.png", new BoundingBox(29.5, -1, 0, 37, 4, 0), 1800, 1200);
        OnPaper("stair-section-drawing-on-paper-1-50.png", new BoundingBox(29.5, -1, 0, 36.5, 4, 0));
        Guid level = GroundFloor;
        OnPaper("stairs-plan-view-on-paper-1-50.png", new BoundingBox(-1, 3, 0, 5, 8, 0), v => LevelViews.SetCut(v, level));
    }

    [Test]
    public void ThePanelAndTheWindowOfStylesLookRight()
    {
        _ = Folder;
        Guid made = TwoFlights("_NumberOfSteps=12");
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(made)!;
            SettingsForm panel = SettingsForm.Open(Doc, ObjectKind.Stair, known.Record.Settings(), true)!;
            panel.Settings.Show(Doc, [SettingField.WithSizes(ObjectKind.Stair, known.Record.Settings(), known.Sizes, Doc)]);
            window = panel;
        });
        Picture(window, "stair-properties.png");
        foreach (int? steps in new int?[] { null, 12 })
        {
            OnRhino.Do(() =>
            {
                System.Text.Json.Nodes.JsonObject settings = SettingField.Starting(ObjectKind.Stair);
                window = SettingsForm.Open(Doc, ObjectKind.Stair, settings, true)!;
                settings["steps"] = steps;
                ((SettingsForm)window).Refresh();
            });
            Picture(window, $"stair-settings-while-drawing{(steps is null ? "" : "-not-comfortable")}.png");
        }
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            StairsDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.Stair));
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(760, 400), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, "stair-styles.png");
    }
}
