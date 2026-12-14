using CurvaLite.Core;
using CurvaLite.UI;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with tags.</summary>
public abstract class TagsTest : SpacesTest
{
    protected const string Starting = "Door or window tag";

    private protected Guid Tag(Guid element, string options = "") => Make($"_-Tag {options} _SelID {element} _Enter", ObjectKind.Tag);

    /// <summary>A door in a wall along x, with a mark and a tag.</summary>
    private protected (Guid Wall, Guid Door, Guid Tag) TaggedDoor(string mark = "D3", double y = 0)
    {
        Guid wall = Wall(0, y, 6, y);
        Guid door = Door(3, y);
        Mark(door, mark);
        return (wall, door, Tag(door));
    }

    private protected static void Mark(Guid element, string mark) => PanelTests.Change(Record(element).Kind, [element], "tag", mark);

    private protected static void SetTag(Guid tag, string key, string typed) => PanelTests.Change(ObjectKind.Tag, [tag], key, typed);

    /// <summary>What a tag says, line by line.</summary>
    private protected static string[] Words(Guid tag) => [.. Known(tag).Tag!.Texts.Select(t => t.Text)];

    /// <summary>Where a tag lies in the model.</summary>
    private protected static Point3d At(Guid tag) =>
        OnRhino.Get(() => ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(tag)).InsertionPoint);

    private protected static void InWindow(Action<TagsDialog, StyleDraft> use) => InWindow(ObjectKind.Tag, draft => new TagsDialog(Doc, draft), use);

    private protected static TagStyle TagStyleNamed(string name) =>
        OnRhino.Get(() => (TagStyle)StyleStore.AllOf(Doc, ObjectKind.Tag).Single(s => s.Name == name));
}
