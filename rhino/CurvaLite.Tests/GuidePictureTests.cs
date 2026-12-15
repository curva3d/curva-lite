using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of guides, to look at.</summary>
public sealed class GuidePictureTests : GuidesTest
{
    [Test]
    public void GuidesLookRight()
    {
        _ = Folder;
        AddLevel(3);
        Type("_-GuideGrid _Rows=2 _Columns=3 _FirstRow=A _FirstColumn=1 0,0 8,6");
        Walls(0, 0, 8, 6);
        Wall(4, 0, 4, 6);
        Column(4, 6);
        Column(8, 0);
        GuideStyle start = OnRhino.Get(() => (GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).Single());
        Edit(Edits.AddStyle(start with { Name = "Hexagon along", Label = "hexagon", TextDirection = "along", TextPlace = "start" }, ObjectKind.Guide));
        Guid slanted = Guide(-1, 7, 9, 9, "_Style=Hexagon_along _Label=S1");
        Select();
        foreach (string mode in new[] { "Wireframe", "Shaded", "Technical" })
        {
            Show("Top", new(-2, -2, 0, 10, 10, 3));
            Save($"guide-top-{mode.ToLowerInvariant()}", "Top", mode);
        }
        Show("Perspective", new(-1, -1, 0, 9, 7, 3));
        Save("guide-3d", "Perspective", "Shaded");
        Show("Front", new(-2, 0, -2, 10, 0, 8));
        Save("guide-front", "Front", "Shaded");
        Show("Right", new(0, -2, -2, 0, 10, 8));
        Save("guide-right", "Right", "Wireframe");
        Activate("Top");
        Plan(-2, -2, 10, 10, 20, 0);
        SavePicture("guide-plan-drawing.png", new BoundingBox(19, -1, 0, 33, 13, 0), 1800, 1600);
        OnPaper("guide-model-on-paper-1-50.png", new BoundingBox(-1, -1, 0, 9, 7, 0));
        MoveWithRhino([slanted], 0, 1);
        MoveWithRhino([Ids(ObjectKind.Guide).First(id => GuideLabelOf(id) == "2")], 1);
        Show("Top", new(-2, -2, 0, 10, 11, 3));
        Save("guide-top-after-moving-guide-2", "Top", "Shaded");
    }

    [Test]
    public void ThePanelTheWindowOfStylesAndThePreviewLookRight()
    {
        _ = Folder;
        Guid guide = Guide(0, 0, 0, 6);
        Guid wall = Wall(0, 1, 0, 5);
        Form window = null!;
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Guide);
            page.Show(Doc, [guide]);
            window = new Form { Content = page.Settings, ClientSize = new Eto.Drawing.Size(340, 300), ShowActivated = false, Title = "Guide" };
            window.Show();
        });
        Picture(window, "guide-panel.png");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            GuidesDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.Guide));
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(640, 480), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, "guide-styles.png");
        Show("Top", new(-2, -1, 0, 3, 8, 3));
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            preview.Show(GuideEdits.MoveWith([guide], MoveBy(1.5), []));
            Save("guide-preview-of-moving", "Top", "Wireframe");
        });
        Assert.That(Middle(wall).X, Is.EqualTo(0).Within(1e-6), "a preview changes nothing");
    }
}
