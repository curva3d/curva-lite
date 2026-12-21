using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The table style window with lists instead of typed codes: values, sorting and sharing rows.</summary>
public sealed class TableListTests : TablesTest
{
    private static void InDialog(Action<TablesDialog, StyleDraft> use) => InWindow(ObjectKind.Table, draft => new TablesDialog(Doc, draft), use);

    [Test]
    public void TheValueTabHasLinesForATypeAndAStyleAndKeepsThemWhenATypeIsUnticked()
    {
        OneAction(() => InDialog((w, draft) =>
        {
            w.Select("Rooms");
            w.SelectColumn(1);
            int before = w.ValueLines.Count;
            w.AddValueLine();
            Assert.That(w.ValueLines, Has.Count.EqualTo(before + 1));
            TablesDialog.ValueLine line = w.ValueLines[^1];
            Assert.That((line.Kind, line.Style), Is.EqualTo(("space", TablesDialog.AllStyles)));
            line.Value = "Perimeter";
            Assert.That(w.SelectedByKind["space"], Is.EqualTo("perimeter"));
            w.ValueLines[^1].Style = "Office";
            Assert.That(w.ValueLines, Has.Count.EqualTo(before + 1), "the grid keeps its lines while a cell is edited");
            Assert.That(w.SelectedByKind, Does.ContainKey("space/Office").And.Not.ContainKey("space"));
            w.AddValueLine();
            w.ValueLines.First(l => l.Style == TablesDialog.AllStyles).Value = "Width";
            Assert.That(w.SelectedByKind, Does.ContainKey("space/Office").And.ContainKey("space"));
            w.RemoveValueLine(w.ValueLines.ToList().FindIndex(l => l.Style == "Office"));
            Assert.That(w.SelectedByKind, Does.Not.ContainKey("space/Office").And.ContainKey("space"));
            Assert.That(w.SelectedByKind["space"], Is.EqualTo("width"));
            Assert.That(draft.Error, Is.Null);
        }));
    }

    [Test]
    public void TheStylesOfTheListAreSortedByNameAndANewOneIsChosen()
    {
        OneAction(() => InDialog((w, draft) =>
        {
            w.Select("Rooms");
            w.Duplicate();
            string[] listed = [.. w.ListedNames];
            Assert.That(listed, Is.EqualTo(listed.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)));
            Assert.That(listed, Does.Contain("Rooms copy"));
            Assert.That(w.Chosen!.Name, Is.EqualTo("Rooms copy"));
            w.Select("Rooms");
            Assert.That(w.Chosen!.Name, Is.EqualTo("Rooms"));
        }));
    }

    [Test]
    public void ATableStyleHasAFontForItsLetters()
    {
        OneAction(() => InDialog((w, draft) =>
        {
            w.Select("Rooms");
            Assert.That(w.Values.Select(v => v.Label), Does.Contain("Font"));
            w.Type("font", "Courier New");
            Assert.That(draft.Error, Is.Null);
        }));
        TableStyle rooms = (TableStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Table).Single(s => s.Name == "Rooms"));
        Assert.That(rooms.Font, Is.EqualTo("Courier New"));
    }

    [Test]
    public void ColumnsShowAValueChosenByItsPlainName()
    {
        OneAction(() => InDialog((w, draft) =>
        {
            w.Select("Rooms");
            w.AddColumn();
            w.Columns[^1].Shows = "Perimeter";
            Assert.That(w.Columns[^1].Column.Value, Is.EqualTo("perimeter"));
            Assert.That(w.Columns[^1].Shows, Is.EqualTo("Perimeter"));
            w.Columns[^1].Others = "window: width; wall: length";
            Assert.That(w.Columns[^1].Column.ByKind, Is.EquivalentTo(new Dictionary<string, string> { ["window"] = "width", ["wall"] = "length" }));
            Assert.That(w.Columns[^1].Column.Value, Is.EqualTo("perimeter"), "the value for the other kinds stays");
            w.Columns[^1].Others = "window: width; window/Big Window: height";
            Assert.That(w.Columns[^1].Column.ByKind, Is.EquivalentTo(new Dictionary<string, string> { ["window"] = "width", ["window/Big Window"] = "height" }), "a line for one style");
            w.Columns[^1].Others = "window: width; wall: length";
            Assert.That(draft.Error, Is.Null);
            w.Columns[^1].Shows = "Something that is not there";
            Assert.That(draft.Error, Does.Contain("Something that is not there"));
        }));
        TableStyle rooms = (TableStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Table).Single(s => s.Name == "Rooms"));
        Assert.That(rooms.Columns[^1].Value, Is.EqualTo("perimeter"));
    }

    [Test]
    public void ARowOfTheSortListHasAColumnAndADirectionAndTheListCanBeChanged()
    {
        OneAction(() => InDialog((w, draft) =>
        {
            w.Select("Rooms");
            Assert.That(w.Sorting.Select(r => (r.Column, r.Direction)), Is.EqualTo(new[] { ("Number", "Up") }));
            w.AddSort();
            Assert.That(w.Sorting.Select(r => r.Column), Is.EqualTo(new[] { "Number", "Name" }), "the first column that is not in the list");
            w.Sorting[1].Direction = "Down";
            Assert.That(w.Chosen!.Sort, Is.EqualTo(new[] { new SortKey(0, false), new SortKey(1, true) }));
            w.MoveSort(1, -1);
            Assert.That(w.Chosen!.Sort, Is.EqualTo(new[] { new SortKey(1, true), new SortKey(0, false) }));
            w.Sorting[0].Column = "Height";
            Assert.That(w.Chosen!.Sort[0], Is.EqualTo(new SortKey(3, true)));
            w.RemoveSort(0);
            w.RemoveSort(0);
            Assert.That(w.Chosen!.Sort, Is.Empty);
            Assert.That(draft.Error, Is.Null);
        }));
    }

    [Test]
    public void SharingIsTickedPerColumnAndWithoutAQuantityColumnTheUserIsAsked()
    {
        InDialog((w, draft) =>
        {
            w.Select("Doors");
            Assert.That(w.Shared, Is.EquivalentTo(new[] { "Mark", "Width", "Height", "Style" }));
            w.Select("Rooms");
            Assert.That(w.Shared, Is.Empty);
            w.AskForQuantity = () => false;
            w.Share("Name", true);
            Assert.That((w.Chosen!.Group, w.Chosen.Columns.Length, w.Shared), Is.EqualTo((Array.Empty<int>(), 4, Array.Empty<string>())), "no: nothing is ticked");
            w.AskForQuantity = () => true;
            w.Share("Name", true);
            Assert.That(w.Chosen!.Columns[^1].Value, Is.EqualTo("quantity"));
            Assert.That(w.Chosen.Group, Is.EqualTo(new[] { 1 }));
            Assert.That(w.Shared, Is.EqualTo(new[] { "Name" }));
            w.Share("Name", false);
            Assert.That(w.Chosen!.Group, Is.Empty);
            Assert.That(draft.Error, Is.Null);
        });
        InPanel(p => p.New());
    }
}
