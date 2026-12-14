using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of spaces, to look at.</summary>
public sealed class SpacePictureTests : SpacesTest
{
    private static void Name(Guid space, string name) => PanelTests.Change(ObjectKind.Space, [space], "name", name);

    [Test]
    public void SpacesLookRight()
    {
        _ = Folder;
        AddLevel(3);
        Walls(0, 0, 8, 6);
        Wall(5, 0, 5, 6);
        Wall(5, 3, 8, 3);
        Door(2, 0);
        Column(2.5, 3);
        Make("_-FloorSlab -0.15,-0.15 8.15,6.15 _Enter", ObjectKind.Slab);
        Name(Space(1.2, 4.5, "_Style=Room"), "Living room");
        Name(Space(6.5, 4.8, "_Style=Room_with_lines"), "Kitchen");
        Name(Space(6.5, 1.8, "_Style=Room _AreaType=Built"), "Bath");
        Guid first = Ids(ObjectKind.Space)[0];
        Select();
        foreach (string mode in new[] { "Wireframe", "Shaded", "Rendered", "Technical" })
        {
            Show("Top", new(-0.5, -0.5, 0, 8.5, 6.5, 3));
            On("Floor 1", (p, _) => p.ToggleCut());
            Save($"space-floor-plan-{mode.ToLowerInvariant()}", "Top", mode);
            On("Floor 1", (p, _) => p.ToggleCut());
        }
        Show("Top", new(-0.5, -0.5, 0, 8.5, 6.5, 3));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select(first);
        Save("space-selected", "Top", "Shaded");
        Select();
        On("Floor 1", (p, _) => p.ToggleCut());
        OnRhino.Do(() => Ids(ObjectKind.Wall).Take(2).ToList().ForEach(w => Doc.Objects.Hide(w, true)));
        Show("Perspective", new(0, 0, 0, 8, 6, 3));
        Save("space-3d", "Perspective", "Shaded");
        OnRhino.Do(() => Ids(ObjectKind.Wall).ToList().ForEach(w => Doc.Objects.Show(w, true)));
        Plan(-1, -1, 9, 7, 20, 0);
        SavePicture("space-plan-drawing.png", new BoundingBox(19.5, -1, 0, 30.5, 8.5, 0), 1800, 1500);
        OnPaper("space-plan-on-paper-1-50.png", new BoundingBox(20, 0, 0, 30, 8, 0));
        OnPaper("space-model-on-paper-1-50.png", new BoundingBox(0, 0, 0, 8, 6, 0));
    }

    [Test]
    public void ThePanelTheWindowOfStylesAndThePreviewLookRight()
    {
        _ = Folder;
        Walls(0, 0, 6, 4);
        Guid made = Space(2, 2);
        Form window = null!;
        OnRhino.Do(() => window = SettingsForm.Open(Doc, ObjectKind.Space, SettingField.Starting(ObjectKind.Space), true)!);
        Picture(window, "space-panel.png");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            SpacesDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.Space));
            dialog.Select(Lined);
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(640, 460), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, "space-styles.png");
        Show("Perspective", new(0, 0, 0, 6, 4, 3));
        OnRhino.Do(() =>
        {
            Doc.Objects.Delete(made, true);
            using PreviewConduit preview = new(Doc);
            preview.Show(SpaceEdits.Add(Guid.NewGuid(), SpaceEdits.Room([2, 2]), 0, SpatialElements.Around(Doc), SettingField.Starting(ObjectKind.Space)));
            Save("space-preview", "Perspective", "Shaded");
        });
    }
}
