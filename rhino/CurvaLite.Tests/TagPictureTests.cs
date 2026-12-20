using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of tags, to look at.</summary>
public sealed class TagPictureTests : TagsTest
{
    [Test]
    public void TagsLookRight()
    {
        _ = Folder;
        AddLevel(3);
        Walls(0, 0, 8, 6);
        Guid inner = Wall(5, 0, 5, 6);
        Guid[] doors = [Door(2, 0), Make($"_-Door {DoorSize} 5,3 4,3 _Enter", ObjectKind.Door)];
        Guid window = Make($"_-Window {WindowSize} 2.5,6 2.5,5 _Enter", ObjectKind.Window);
        Guid column = Column(2.5, 3);
        Mark(doors[0], "D1");
        Mark(doors[1], "D2");
        Mark(window, "W12");
        Mark(column, "C1");
        Space(1.2, 4.5, "_Style=Room");
        Guid other = Space(6.5, 4.8, "_Style=Room_with_lines");
        Mark(other, "0.2");
        TagStyle start = TagStyleNamed(Starting);
        Edit(
            Edits.AddStyle(start with { Name = "Hexagon", Frame = "hexagon" }, ObjectKind.Tag),
            Edits.AddStyle(start with { Name = "Rectangle", Frame = "rectangle", Text = "%<tag>%\\n%<profile.width>% x %<profile.height>%" }, ObjectKind.Tag),
            Edits.AddStyle(start with { Name = "No frame", Frame = "none", Text = "%<style.name>%, %<length>% m" }, ObjectKind.Tag));
        Select();
        foreach (Guid opening in new[] { doors[0], doors[1], window })
        {
            Tag(opening, "_Style=Door_or_window_tag");
        }
        Tag(column, "_Style=Rectangle");
        Tag(other, "_Style=Hexagon");
        Tag(inner, "_Style=No_frame _Orientation=_Aligned_with_object");
        Select();
        foreach (string mode in new[] { "Wireframe", "Shaded", "Rendered", "Technical" })
        {
            Show("Top", new(-0.5, -1, 0, 8.5, 6.5, 3));
            On("Floor 1", (p, _) => p.ToggleCut());
            Save($"tag-floor-plan-{mode.ToLowerInvariant()}", "Top", mode);
            On("Floor 1", (p, _) => p.ToggleCut());
        }
        Show("Perspective", new(0, 0, 0, 8, 6, 3));
        Save("tag-3d", "Perspective", "Shaded");
        Activate("Top");
        Plan(-1, -1.5, 9, 7, 20, 0);
        SavePicture("tag-plan-drawing.png", new BoundingBox(19.5, -1, 0, 30.5, 9, 0), 1800, 1600);
        OnPaper("tag-plan-on-paper-1-50.png", new BoundingBox(20, 0, 0, 30, 8, 0));
        OnPaper("tag-model-on-paper-1-50.png", new BoundingBox(0, 0, 0, 8, 6, 0));
    }

    [Test]
    public void ThePanelTheWindowOfStylesAndThePreviewLookRight()
    {
        _ = Folder;
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        Form window = null!;
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Tag);
            page.Show(Doc, [tag]);
            window = new Form { Content = page.Settings, ClientSize = new Eto.Drawing.Size(340, 260), ShowActivated = false, Title = "Tag" };
            window.Show();
        });
        Picture(window, "tag-panel.png");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            TagsDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.Tag));
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(640, 320), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, "tag-styles.png");
        Show("Top", new(0, -2, 0, 6, 2, 3));
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            preview.Show(new[]
            {
                Edits.Transform([door], new System.Text.Json.Nodes.JsonObject { ["kind"] = "move", ["by"] = Edits.Numbers(1.5, 0, 0) }),
                TagEdits.Add(Guid.NewGuid(), wall, [1, -1], LevelStore.Of(Doc).List, SettingField.Starting(ObjectKind.Tag)),
            });
            Save("tag-preview", "Top", "Wireframe");
        });
    }
}
