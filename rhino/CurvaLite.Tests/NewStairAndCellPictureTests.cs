using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of a spiral stair and of a stair of boards, to look at.</summary>
public sealed class SpiralAndBoardsPictureTests : StairsTest
{
    [Test]
    public void SpiralAndBoardStairsLookRight()
    {
        _ = Folder;
        AddLevel(3);
        Guid spiral = Make("_-Stair _Spiral 0,0 1,0", ObjectKind.Stair);
        BoundingBox around = new(-2.5, -2.5, 0, 2.5, 2.5, 3);
        Show("Perspective", around);
        Save("spiral-stair-3d", "Perspective", "Shaded");
        Activate("Top");
        Show("Top", around);
        Save("spiral-stair-top", "Top", "Wireframe");
        OpenPanel(spiral, "spiral-stair-panel.png");
        Delete(spiral);

        Guid boards = Make($"_-Stair {Calculated} 0,0 9,0 _Enter", ObjectKind.Stair);
        OneAction(() => InWindow(ObjectKind.Stair, draft => new StairsDialog(Doc, draft), (w, draft) =>
        {
            w.Type("boards", "Yes");
            Assert.That(draft.Error, Is.Null);
        }));
        BoundingBox flight = new(-0.5, -1, 0, 4.5, 1, 3);
        Show("Perspective", flight);
        Save("stair-of-boards-3d", "Perspective", "Shaded");
        Activate("Front");
        Show("Front", flight);
        Save("stair-of-boards-front", "Front", "Shaded");
        OpenPanel(boards, "stair-of-boards-panel.png");
        StyleWindow(draft => new StairsDialog(Doc, draft), ObjectKind.Stair, "stair-of-boards-styles.png");
    }

    private static void OpenPanel(Guid stair, string name)
    {
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(stair)!;
            SettingsForm panel = SettingsForm.Open(Doc, ObjectKind.Stair, known.Record.Settings(), true)!;
            panel.Settings.Show(Doc, [SettingField.WithSizes(ObjectKind.Stair, known.Record.Settings(), known.Sizes, Doc)]);
            window = panel;
        });
        Picture(window, name);
    }

    private static void Delete(Guid stair) => OnRhino.Do(() => Doc.Objects.Delete(stair, true));

    internal static void StyleWindow<T>(Func<StyleDraft, T> make, ObjectKind kind, string name)
        where T : StylesWindow
    {
        Form window = null!;
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            T dialog = make(new StyleDraft(Models.For(Doc), preview, kind));
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(760, 800), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, name);
    }
}

/// <summary>Pictures of the supports of a curtain wall and of a cell that is divided, to look at.</summary>
public sealed class SupportsAndCellPictureTests : CurtainWallsTest
{
    [Test]
    public void SupportsAndADividedCellLookRight()
    {
        _ = Folder;
        Guid wall = Curtain("0,0", "6,0");
        Curtain("6,5", "0,5");
        BoundingBox front = new(0, -0.5, 0, 6, 0.5, 3);
        OneAction(() => Type($"_-CurtainWallCellMaterial _SelID {wall} 4.4,0,1.5 _Enter _Grid 3 2"));
        OneAction(() => Type($"_-CurtainWallCellMaterial _SelID {wall} 1.5,0,1.5 _Enter _Empty"));
        Activate("Front");
        Show("Front", front);
        Save("curtain-wall-divided-and-empty-cell-front", "Front", "Shaded");
        Show("Perspective", front);
        Save("curtain-wall-divided-and-empty-cell-3d", "Perspective", "Shaded");
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("supports", "Yes");
            Assert.That(draft.Error, Is.Null);
        }));
        BoundingBox both = new(0, -0.5, 0, 6, 5.5, 3);
        Show("Perspective", both);
        Save("curtain-wall-supports-3d", "Perspective", "Shaded");
        Activate("Top");
        Show("Top", both);
        Save("curtain-wall-supports-top", "Top", "Wireframe");
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(wall)!;
            SettingsForm panel = SettingsForm.Open(Doc, ObjectKind.CurtainWall, known.Record.Settings(), true)!;
            panel.Settings.Show(Doc, [SettingField.WithSizes(ObjectKind.CurtainWall, known.Record.Settings(), known.Sizes, Doc)]);
            window = panel;
        });
        Picture(window, "curtain-wall-panel.png");
        SpiralAndBoardsPictureTests.StyleWindow(draft => new CurtainWallsDialog(Doc, draft), ObjectKind.CurtainWall, "curtain-wall-supports-styles.png");
    }
}
