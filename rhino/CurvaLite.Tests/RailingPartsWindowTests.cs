using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The list of a railing style's parts in its window: it shows the parts, and its arrows save the new order.</summary>
public sealed class RailingPartsWindowTests : MembersTest
{
    [Test]
    public void TheWindowListsTheRailingPartsAndAnArrowSavesTheNewOrder()
    {
        InWindow(ObjectKind.Railing, draft => new RailingsDialog(Doc, draft), (window, draft) =>
        {
            window.Select(draft.Styles[0].Name);
            JsonArray before = RailingPartList.Of(window.Chosen!);
            string[] titles = RailingPartList.Titles(before);
            Assert.That(window.RailingParts!.Listed, Is.EqualTo(titles), "the list shows the parts of the style, in order");
            window.RailingParts.Choose(titles[1]);
            window.RailingParts.MoveChosen(true);
            JsonArray after = RailingPartList.Of(window.Chosen!);
            Assert.That(after.Count, Is.EqualTo(before.Count), "a move keeps every part");
            Assert.That(RailingPartList.KindOf(after[0]), Is.EqualTo(RailingPartList.KindOf(before[1])), "the part moved up is first");
            Assert.That(RailingPartList.KindOf(after[1]), Is.EqualTo(RailingPartList.KindOf(before[0])), "the part it passed is second");
            Assert.That(window.Chosen!.Parts, Is.Not.Null, "the style saves its own list once it is moved");
        });
    }

    [Test]
    public void AddingAndRemovingPartsChangesTheListAndTheLastPartStays()
    {
        InWindow(ObjectKind.Railing, draft => new RailingsDialog(Doc, draft), (window, draft) =>
        {
            window.Select(draft.Styles[0].Name);
            int first = RailingPartList.Of(window.Chosen!).Count;
            window.RailingParts!.AddFromMenu(RailingPartList.Label("bar"));
            JsonArray added = RailingPartList.Of(window.Chosen!);
            Assert.That(added.Count, Is.EqualTo(first + 1), "a part is added at the end");
            Assert.That(RailingPartList.KindOf(added[^1]), Is.EqualTo("bar"));
            Assert.That(window.IsShown("post_size"), Is.False, "a style with its own list hides the fixed values the list replaces");

            string[] titles = RailingPartList.Titles(added);
            window.RailingParts.Choose(titles[^1]);
            window.RailingParts.RemoveChosen();
            Assert.That(RailingPartList.Of(window.Chosen!).Count, Is.EqualTo(first), "the part is taken out again");

            while (RailingPartList.Of(window.Chosen!).Count > 1)
            {
                window.RailingParts.Choose(RailingPartList.Titles(RailingPartList.Of(window.Chosen!))[0]);
                window.RailingParts.RemoveChosen();
            }
            window.RailingParts.Choose(RailingPartList.Titles(RailingPartList.Of(window.Chosen!))[0]);
            window.RailingParts.RemoveChosen();
            Assert.That(RailingPartList.Of(window.Chosen!).Count, Is.EqualTo(1), "a style keeps its last part");
        });
    }
}
