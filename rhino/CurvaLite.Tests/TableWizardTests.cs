using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The steps that make and change a table style, as docs/behaviour/35-table-windows.md says.</summary>
public sealed class TableWizardTests : TablesTest
{
    private static void InDialog(Action<TablesDialog, StyleDraft> use) => InWindow(ObjectKind.Table, draft => new TablesDialog(Doc, draft), use);

    private static T OnWizard<T>(TableStyle? existing, string[] used, Func<TableWizard, T> use) =>
        OnRhino.Get(() =>
        {
            using TableWizard wizard = new(used, existing);
            return use(wizard);
        });

    [Test]
    public void EachStepSaysWhatIsMissingAndBackKeepsWhatWasChosen()
    {
        OnWizard<int>(null, ["Rooms"], w =>
        {
            w.Next();
            Assert.That((w.Step, w.Message), Is.EqualTo((1, "The style needs a name.")));
            w.SetName("rooms");
            w.Next();
            Assert.That(w.Message, Does.Contain("already a style named"));
            w.SetName("Fire doors");
            w.Next();
            Assert.That(w.Step, Is.EqualTo(2));
            w.Next();
            Assert.That(w.Message, Does.Contain("at least one kind"));
            w.Tick("door", true);
            w.Next();
            Assert.That(w.Step, Is.EqualTo(3));
            w.Next();
            Assert.That(w.Message, Does.Contain("at least one column"));
            w.AddColumn("Mark", "Tag");
            w.AddColumn("Width", "Width");
            w.Next();
            Assert.That(w.Step, Is.EqualTo(4));
            w.Back();
            w.Back();
            w.Back();
            Assert.That((w.Step, w.Name, w.Kinds, w.Columns.Select(c => c.Title)), Is.EqualTo((1, "Fire doors", new[] { "door" }, new[] { "Mark", "Width" })));
            return 0;
        });
    }

    [Test]
    public void GoingThroughTheStepsAgainChangesNothingByItself()
    {
        TableColumn Column(string title, string value, string total) => new(title, value, [], true, false, total, "All", true);
        TableStyle old = new(
            "Doors", ["door"], [Column("Pieces", "quantity", "sum"), Column("Mark", "tag", "none"), Column("Width", "width", "average")],
            [new SortKey(2, true), new SortKey(0, false)], [1], 3, "#ff0000", "Arial", "Notes");
        TableStyle again = OnWizard(old, [], w => w.Made());
        Assert.That(again.Columns, Is.EqualTo(old.Columns));
        Assert.That((again.Sort, again.Group, again.TextHeight, again.LineColour, again.Font, again.AnnotationStyle),
            Is.EqualTo((old.Sort, old.Group, old.TextHeight, old.LineColour, old.Font, old.AnnotationStyle)));
        // The sort goes with its column.
        TableStyle moved = OnWizard(old, [], w =>
        {
            w.MoveColumn(1, -1);
            return w.Made();
        });
        Assert.That(moved.Columns.Select(c => c.Title), Is.EqualTo(new[] { "Pieces", "Width", "Mark" }));
        Assert.That((moved.Sort, moved.Group), Is.EqualTo((new[] { new SortKey(1, true), new SortKey(0, false) }, new[] { 2 })));
    }

    [Test]
    public void WhatAColumnShowsIsChosenFromTheListAndStays()
    {
        string[] made = OnWizard(null, [], w =>
        {
            w.AddColumn("First", "Name");
            w.AddColumn("Second", "Name");
            w.ChooseShows(1, "Volume");
            w.ChooseShows(0, "Description");
            return w.Columns.Select(c => ValueCodes.NameOf(c.Value)).ToArray();
        });
        Assert.That(made, Is.EqualTo(new[] { "Description", "Volume" }));
    }

    [Test]
    public void TheQuantityStepSharesRowsOnlyWithAQuantityColumnAndThePreviewSaysSo()
    {
        TableStyle made = OnWizard(null, [], w =>
        {
            w.SetName("Doors by width");
            w.Tick("door", true);
            w.Tick("window", true);
            w.AddColumn("Mark", "Tag");
            w.AddColumn("Width", "Width");
            w.AddColumn("Height", "Height");
            w.MoveColumn(2, -1);
            Assert.That(w.Columns.Select(c => c.Title), Is.EqualTo(new[] { "Mark", "Height", "Width" }));
            w.Share("Width", true);
            Assert.That(w.Shared, Is.Empty, "without a quantity column nothing is shared");
            w.SetQuantity(true);
            w.Share("Width", true);
            w.Share("Height", true);
            Assert.That(w.Preview, Does.Contain("Mark | Height | Width | Quantity").And.Contain("shared by Height, Width"));
            w.Share("Height", false);
            return w.Made();
        });
        Assert.That(made.Kinds, Is.EqualTo(new[] { "door", "window" }));
        Assert.That(made.Columns.Select(c => (c.Title, c.Value)), Is.EqualTo(new[] { ("Mark", "tag"), ("Height", "height"), ("Width", "width"), ("Quantity", "quantity") }));
        Assert.That(made.Group, Is.EqualTo(new[] { 2 }));
    }

    [Test]
    public void NewAsksTheStepsAndAddsTheStyleAndStepsChangeTheChosenOne()
    {
        TablesDialog.ShowSteps = w =>
        {
            w.SetName("Plain doors");
            w.Tick("door", true);
            w.AddColumn("Mark", "Tag");
            w.SetQuantity(true);
            return w.Made();
        };
        try
        {
            OneAction(() => InDialog((w, draft) =>
            {
                w.NewStyle();
                Assert.That(draft.Error, Is.Null);
                Assert.That(draft.Styles.Select(s => s.Name), Does.Contain("Plain doors"));
            }));
            TableStyle plain = (TableStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Table).Single(s => s.Name == "Plain doors"));
            Assert.That(plain.Columns.Select(c => c.Value), Is.EqualTo(new[] { "tag", "quantity" }));
            TablesDialog.ShowSteps = w =>
            {
                Assert.That((w.Name, w.WithQuantity, w.Columns.Count), Is.EqualTo(("Plain doors", true, 1)), "the steps start with what the style has");
                w.AddColumn("Width", "Width");
                return w.Made();
            };
            OneAction(() => InDialog((w, _) =>
            {
                w.Select("Plain doors");
                w.EditSteps();
            }));
            plain = (TableStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Table).Single(s => s.Name == "Plain doors"));
            Assert.That(plain.Columns.Select(c => c.Title), Is.EqualTo(new[] { "Mark", "Width", "Quantity" }));
        }
        finally
        {
            TablesDialog.ShowSteps = null;
        }
    }

    [Test]
    public void ABorderAroundATotalIsDrawnHeavier()
    {
        ThreeDoors();
        Func<double[]> weights = () => OnRhino.Get(() => Placed().Single().Block.InstanceDefinition.GetObjects()
            .Where(o => o.Geometry is LineCurve).Select(o => o.Attributes.PlotWeight).Distinct().Order().ToArray());
        OneAction(() => Type("_-Table _Style=Doors 20,0,0"));
        Assert.That(weights(), Is.EqualTo(new[] { 0.18 }), "no border: one weight");
        OneAction(() => InDialog((w, _) =>
        {
            w.Select("Doors");
            w.Columns[1].TotalBorder = true;
        }));
        OneAction(() => Type("_UpdateTables"));
        Assert.That(weights(), Is.EqualTo(new[] { 0.18, 0.5 }), "a heavier border around the total");
    }

    [Test]
    public void ACancelledStepsLeaveTheStylesAsTheyAre()
    {
        TablesDialog.ShowSteps = _ => null;
        try
        {
            string[] before = [.. OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Table).Select(s => s.Name))];
            InDialog((w, _) => w.NewStyle());
            Assert.That(OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Table).Select(s => s.Name).ToArray()), Is.EqualTo(before));
        }
        finally
        {
            TablesDialog.ShowSteps = null;
        }
    }
}
