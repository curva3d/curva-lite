using System.Text.Json.Nodes;
using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Tables in the panel: what they list, and what a click, a header and a typed value do.</summary>
public sealed class TableTests : TablesTest
{
    [Test]
    public void TheCommandsAndStartingStylesAreThere()
    {
        Assert.That(OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Table).Select(s => s.Name).ToArray()),
            Is.EqualTo(new[] { "Openings", "Spaces", "Doors", "Windows", "Rooms" }));
        foreach ((string name, Type command) in new[]
        {
            ("Tables", typeof(TablesCommand)), ("Table", typeof(TableCommand)), ("TableStyles", typeof(TableStylesCommand)),
            ("UpdateTables", typeof(UpdateTablesCommand)), ("TableExport", typeof(TableExportCommand)),
        })
        {
            Assert.That(OnRhino.Get(() => Rhino.Commands.Command.LookupCommandId(name, true)), Is.EqualTo(command.GUID), name);
        }
    }

    [Test]
    public void ANewTableListsTheDoorsByMarkInOneStep()
    {
        ThreeDoors();
        OneAction(() => InPanel(p => p.New()));
        ShowDoors();
        InPanel(p =>
        {
            Assert.That(p.Tables.Select(t => t.Name), Is.EqualTo(new[] { "Table 1" }));
            Assert.That(p.Showing!.Titles, Is.EqualTo(new[] { "Mark", "Quantity", "Width", "Height", "Style" }));
            Assert.That(Column(p, 0), Is.EqualTo(new[] { "D1", "D2" }));
            Assert.That(Column(p, 1), Is.EqualTo(new[] { "2", "1" }));
            Assert.That(p.Showing.Total![1], Is.EqualTo("Total: 3"));
        });
        OneAction(() => InPanel(p => p.Remove()));
        Assert.That(Tables(), Is.Empty);
    }

    [Test]
    public void ThePanelFollowsTheModel()
    {
        (_, Guid[] doors) = ThreeDoors();
        NewDoorTable();
        TablesPanel panel = OnRhino.Get(() => new TablesPanel());
        try
        {
            OnRhino.Do(() => panel.Follow(null, EventArgs.Empty));
            Assert.That(Column(panel, 1), Is.EqualTo(new[] { "2", "1" }));
            PanelTests.Change(ObjectKind.Door, [doors[0]], "tag", "D1");
            OnRhino.Do(() => panel.Follow(null, EventArgs.Empty));
            Assert.That(Column(panel, 0), Is.EqualTo(new[] { "D1" }));
            Assert.That(Column(panel, 1), Is.EqualTo(new[] { "3" }));
        }
        finally
        {
            OnRhino.Do(panel.Dispose);
        }
    }

    [Test]
    public void ARowSelectsItsObjectsAndSelectedObjectsSelectTheirRows()
    {
        (_, Guid[] doors) = ThreeDoors();
        NewDoorTable();
        InPanel(p =>
        {
            p.SelectRows(0);
            Assert.That(Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id), Is.EquivalentTo(new[] { doors[1], doors[2] }));
            Doc.Objects.UnselectAll();
            Doc.Objects.Select(doors[0]);
            p.Follow(null, EventArgs.Empty);
            Assert.That(p.SelectedRows, Is.EqualTo(new[] { 1 }));
            p.SelectRows(1);
            p.Zoom();
        });
        Assert.That(OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.GetFrustumBoundingBox().Contains(new Point3d(1, 0, 1))), Is.True);
    }

    [Test]
    public void TheMenuOfARowSelectsUnselectsAndClearsAndAddAndRemoveAreForTablesThatAreNotDynamic()
    {
        (_, Guid[] doors) = ThreeDoors();
        NewDoorTable();
        InPanel(p =>
        {
            Assert.That(p.MenuItems, Is.EqualTo(new[]
            {
                "Insert table", "Export", "Add objects", "Remove objects", "Zoom to its objects", "Select its objects",
                "Unselect its objects", "Clear the selection", "Edit the table style",
            }));
            p.SelectRows(0);
            p.UnselectRowObjects();
            Assert.That(Doc.Objects.GetSelectedObjects(false, false), Is.Empty, "unselect");
            p.SelectRowObjects();
            Assert.That(Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id), Is.EquivalentTo(new[] { doors[1], doors[2] }), "select");
            p.ClearSelection();
            Assert.That(Doc.Objects.GetSelectedObjects(false, false), Is.Empty, "clear");
            Assert.That(p.SelectedRows, Is.Empty, "clear the rows");
            Assert.That(p.MenuState(), Is.EqualTo((false, false)), "a dynamic table has its objects by itself");
            p.Change("dynamic", false);
            Assert.That(p.MenuState(), Is.EqualTo((true, true)));
        });
    }

    [Test]
    public void AHeaderClickSortsByItAndTheNextTurnsItRound()
    {
        (_, Guid[] doors) = ThreeDoors();
        Guid more = Door(7, 0);
        Mark(more, "D10");
        NewDoorTable();
        InPanel(p =>
        {
            Assert.That(Column(p, 0), Is.EqualTo(new[] { "D1", "D2", "D10" }));
            p.SortBy(0);
            Assert.That(Column(p, 0), Is.EqualTo(new[] { "D1", "D2", "D10" }));
            p.SortBy(0);
            Assert.That(Column(p, 0), Is.EqualTo(new[] { "D10", "D2", "D1" }));
            p.SortBy(1);
            Assert.That(Column(p, 1), Is.EqualTo(new[] { "1", "1", "2" }));
        });
        Assert.That(doors, Has.Length.EqualTo(3));
    }

    [Test]
    public void TypingInARowChangesAllItsObjectsButNotWhatIsWorkedOut()
    {
        (_, Guid[] doors) = ThreeDoors();
        NewDoorTable();
        OneAction(() => InPanel(p => p.Type(0, 0, "D5")));
        Assert.That(new[] { Setting(doors[1], "tag"), Setting(doors[2], "tag") }.Select(t => t!.GetValue<string>()), Is.All.EqualTo("D5"));
        Assert.That(Setting(doors[0], "tag")!.GetValue<string>(), Is.EqualTo("D2"));
        InPanel(p =>
        {
            p.Type(0, 2, "0.9");
            Assert.That(p.Message, Is.Empty);
            string before = string.Join(",", Column(p, 1));
            p.Type(0, 1, "7");
            Assert.That(p.Message, Does.Contain("Quantity is worked out"));
            Assert.That(string.Join(",", Column(p, 1)), Is.EqualTo(before));
        });
        Assert.That(Setting(doors[0], "width")!.GetValue<double>(), Is.EqualTo(0.9).Within(1e-9));
        AssertRight();
    }

    [Test]
    public void ACellThatIsOnlyLeftChangesNothing()
    {
        const double width = 0.71234567;
        Wall(0, 0, 8, 0);
        Guid door = Door(1, 0);
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Width", CurvaLite.Core.Edits.Change(ObjectKind.Door, [door], "width", width)));
        InPanel(p =>
        {
            p.New();
            string[] cells = p.Showing!.Rows[0].Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                p.Type(0, i, cells[i]);
                Assert.That(p.Message, Is.Empty);
            }
        });
        Assert.That(Setting(door, "width")!.GetValue<double>(), Is.EqualTo(width));
    }

    /// <summary>What a button leaves for its command must not wait for a later one, perhaps in another file.</summary>
    [Test]
    public void APanelDoesNotStartACommandInAnother()
    {
        ThreeDoors();
        NewDoorTable();
        RhinoApp.InvokeOnUiThread(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_-Wall", true));
        Thread.Sleep(500);
        string[] said;
        try
        {
            said = OnRhino.Now(() =>
            {
                Assert.That(Rhino.Commands.Command.InCommand(), Is.True);
                using TablesPanel panel = new();
                panel.Follow(null, EventArgs.Empty);
                List<string> messages = [];
                foreach (Action click in (Action[])[panel.Place, panel.Export])
                {
                    click();
                    messages.Add(panel.Message);
                }
                return messages.ToArray();
            });
        }
        finally
        {
            OnRhino.StopCommand();
        }
        Assert.That(said, Is.All.Contain("Finish the command"));
        Assert.That(OnRhino.Get(() => (TableCommand.Next, TableExportCommand.Next)), Is.EqualTo(((Guid?)null, (Guid?)null)));
    }

    [Test]
    public void ATableThatIsNotDynamicListsOnlyItsObjects()
    {
        ThreeDoors();
        NewDoorTable();
        InPanel(p => p.Change("dynamic", false));
        Assert.That(Tables()[0].Settings.Objects, Has.Length.EqualTo(3));
        Guid more = Door(7, 0);
        InPanel(p => Assert.That(p.Showing!.Total![1], Is.EqualTo("Total: 3")));
        Select(more);
        OneAction(() => InPanel(p => p.Pick(true)));
        InPanel(p => Assert.That(p.Showing!.Total![1], Is.EqualTo("Total: 4")));
        InPanel(p => p.Pick(false));
        InPanel(p => Assert.That(p.Showing!.Total![1], Is.EqualTo("Total: 3")));
        InPanel(p => p.Change("dynamic", true));
        InPanel(p => Assert.That(p.Showing!.Total![1], Is.EqualTo("Total: 4")));
    }

    [Test]
    public void FiltersLeaveOutObjectsByLayerAndStyle()
    {
        (_, Guid[] doors) = ThreeDoors();
        OnLayer(doors[0], "Hidden doors");
        NewDoorTable();
        InPanel(p =>
        {
            Assert.That(p.FilterText, Is.EqualTo("Filters"));
            p.Change("layers", new JsonArray("Hidden doors"));
        });
        InPanel(p =>
        {
            Assert.That(Column(p, 0), Is.EqualTo(new[] { "D1" }));
            Assert.That(p.FilterText, Is.EqualTo("Filters (on)"));
            Assert.That(p.Tables[0].Filtered, Is.EqualTo("Filtered"));
            p.Change("layers", new JsonArray());
            p.Change("styles", new JsonArray(Setting(doors[1], "style")!.GetValue<string>()));
        });
        InPanel(p => Assert.That(p.Showing!.Rows, Is.Empty));
        AssertRight();
    }

    [Test]
    public void TheTableStylesWindowChangesColumnsSortAndRows()
    {
        ThreeDoors();
        NewDoorTable();
        OneAction(() => InWindow(ObjectKind.Table, draft => new TablesDialog(Doc, draft), (w, _) =>
        {
            w.Select("Doors");
            w.AddColumn();
            w.Columns[^1].Title = "Description";
            w.Columns[^1].Value = "description; window: height";
            w.Type("group", "Mark, Width, Height, Style, Description");
            w.Type("sort", "Mark down");
            w.Type("text_height", "3");
            Assert.That(w.Values.First(v => v.Label == "Sort by").Value, Is.EqualTo("Mark down"));
        }));
        TableStyle style = OnRhino.Get(() => (TableStyle)StyleStore.AllOf(Doc, ObjectKind.Table).Single(s => s.Name == "Doors"));
        Assert.That(style.Columns[^1].ByKind, Is.EquivalentTo(new Dictionary<string, string> { ["window"] = "height" }));
        Assert.That(style.Sort, Is.EqualTo(new[] { new SortKey(0, true) }));
        Assert.That(style.TextHeight, Is.EqualTo(3));
        InPanel(p => Assert.That(Column(p, 0), Is.EqualTo(new[] { "D2", "D1" })));
        InWindow(ObjectKind.Table, draft => new TablesDialog(Doc, draft), (w, draft) =>
        {
            w.Select("Doors");
            w.Type("group", "Nothing");
            Assert.That(draft.Error, Is.Not.Null);
        });
    }
}
