using CurvaLite.Core;
using NUnit.Framework;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>Texts of tags and columns of tables that use a code that is not a value are refused, and the message says which.</summary>
public sealed class RefusedCodeTests : TablesTest
{
    [Test]
    public void ATagTextWithACodeThatIsNoValueIsRefusedAndSaysWhich()
    {
        (_, _, Guid tag) = TaggedDoor();
        string refused = "";
        try
        {
            Edit(Edits.Change(ObjectKind.Tag, [tag], "text", "%<colour>%"));
        }
        catch (CoreException e)
        {
            refused = e.Message;
        }
        Assert.That(refused, Does.Contain("colour").And.Contain("name").And.Contain("layerThicknesses"));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3" }), "it stays as it was");
        // The same in the panel, where the message goes to the command line.
        OnRhino.Do(RhinoApp.ClearCommandHistoryWindow);
        PanelTests.Change(ObjectKind.Tag, [tag], "text", "%<colour>%");
        Assert.That(OnRhino.Get(() => RhinoApp.CommandHistoryWindowText), Does.Contain("colour"));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3" }));
    }

    [Test]
    public void EveryValueThatExistsIsAccepted()
    {
        (_, _, Guid tag) = TaggedDoor();
        OneAction(() => SetTag(tag, "text", "Door %<element.tag>% %<width>% %<style.name>% %<layerThicknesses[0]>% %<profile.width>%"));
        Assert.That(Words(tag).Single(), Does.StartWith("Door D3 "));
    }

    [Test]
    public void AColumnThatShowsACodeThatIsNoValueIsRefused()
    {
        ThreeDoors();
        InWindow(ObjectKind.Table, draft => new UI.TablesDialog(Doc, draft), (w, draft) =>
        {
            w.Select("Doors");
            w.AddColumn();
            w.Columns[^1].Title = "Colour";
            w.Columns[^1].Value = "colour";
            Assert.That(draft.Error, Does.Contain("Colour").And.Contain("colour"));
            w.Columns[^1].Value = "description; window: nothing";
            Assert.That(draft.Error, Does.Contain("nothing"), "also the value for one kind");
            w.Columns[^1].Value = "description; window: height";
            Assert.That(draft.Error, Is.Null);
        });
    }
}
