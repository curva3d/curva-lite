using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using CurvaLite.Commands;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.UI;

/// <summary>A table as a row of the panel. A change in a cell changes the table.</summary>
internal sealed class TableItem(Table table, Action<Table, string, JsonNode?> change)
{
    public Table Table => table;

    public string Name
    {
        get => table.Settings.Name;
        set => change(table, "name", value);
    }

    /// <summary>An object, as a list cell wants it.</summary>
    public object Style
    {
        get => table.Settings.Style;
        set => change(table, "style", value as string ?? table.Settings.Style);
    }

    public bool Dynamic
    {
        get => table.Settings.Dynamic;
        set => change(table, "dynamic", value);
    }

    public string Filtered => table.Settings.IsFiltered ? "Filtered" : "";
}

/// <summary>A row of the chosen table.</summary>
internal sealed record TableLine(ShownRow Row);

/// <summary>
/// The panel with the tables of the document, and below them the rows of the chosen one, always up to date. A click on a
/// row selects its objects, a double-click zooms to them, and objects that are selected in the model select their rows.
/// </summary>
[Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a56")]
public sealed partial class TablesPanel : Panel
{
    /// <summary>What the rows were made from. When it is another one, they are made again.</summary>
    private sealed record Source(uint Doc, int Revision, object Tables, object Styles, Guid? Chosen, SortKey? Sort);

    private readonly GridView tables = new() { AllowMultipleSelection = false, ShowHeader = true, Height = 110 };
    private readonly GridView lines = new() { AllowMultipleSelection = true, ShowHeader = true };
    private readonly ObservableCollection<TableItem> items = [];
    private readonly ObservableCollection<TableLine> rows = [];
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 32 };
    private readonly Button filters;
    private readonly ComboBoxCell styleCell = new() { Binding = Binding.Property((TableItem t) => t.Style) };

    private Source? source;
    private TableContent? content;
    private SortKey? sort;
    private Guid[] selected = [];
    private bool isFollowing;

    /// <summary>Make the panel. Rhino does this when it is shown.</summary>
    public TablesPanel()
    {
        filters = ButtonRow.Button("Filters", ChooseFilters, "Leave out objects by level, style or layer");
        MakeTables();
        lines.SelectionChanged += (_, _) => Highlight();
        lines.CellDoubleClick += (_, _) => Zoom();
        MakeMenu();
        lines.ColumnHeaderClick += (_, e) => SortBy(lines.Columns.IndexOf(e.Column));
        Content = new FittingPage(new TableLayout(
            ButtonRow.Flow(
                ButtonRow.Button("New", New, "Make a table with the first style"),
                ButtonRow.Button("Remove", Remove, "Remove the chosen table, and not what it lists"),
                ButtonRow.Button("Put in model", Place, "Put the chosen table in the model or on the active layout"),
                ButtonRow.Button("Export", Export, "Write the chosen table to an Excel or CSV file"),
                ButtonRow.Button("Styles", EditStyle, "Change the table styles, at the style of the chosen table")),
            new TableRow(tables),
            ButtonRow.Flow(
                filters,
                ButtonRow.Button("Add selected", () => Pick(true), "Let a table that is not dynamic list the selected objects too"),
                ButtonRow.Button("Take out selected", () => Pick(false), "Let a table that is not dynamic leave out the selected objects")),
            new TableRow(lines) { ScaleHeight = true },
            message)
        { Spacing = new Size(6, 6), Padding = new Padding(8) }, 440);
        Load += (_, _) =>
        {
            RhinoApp.Idle += Follow;
            Follow(this, EventArgs.Empty);
        };
        UnLoad += (_, _) => RhinoApp.Idle -= Follow;
    }

    /// <summary>The tables, for tests.</summary>
    internal IReadOnlyList<TableItem> Tables => items;

    /// <summary>What the chosen table shows, for tests.</summary>
    internal TableContent? Showing => content;

    /// <summary>The rows that are selected, for tests.</summary>
    internal IEnumerable<int> SelectedRows => lines.SelectedRows;

    /// <summary>What the panel says below the rows, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>The text on the filter button, which says when a filter is on.</summary>
    internal string FilterText => filters.Text;

    internal Table? Chosen => (tables.SelectedItem as TableItem)?.Table;

    private static RhinoDoc? Doc => RhinoDoc.ActiveDoc;

    /// <summary>Show the tables and rows again when something changed them, and the rows of the objects that are selected.</summary>
    internal void Follow(object? sender, EventArgs e)
    {
        if (Doc is not { } doc || Models.Find(doc) is not { } model)
        {
            return;
        }
        Source now = new(doc.RuntimeSerialNumber, model.Revision, model.Tables.All, model.StylesOf(ObjectKind.Table).Styles, Chosen?.Id, sort);
        if (now != source)
        {
            source = now;
            Show(model, Chosen?.Id);
        }
        Guid[] inModel = [.. doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id)];
        if (!inModel.SequenceEqual(selected))
        {
            selected = inModel;
            Mark(inModel);
        }
    }

    /// <summary>Choose a table as the user does.</summary>
    internal void Choose(Guid id)
    {
        tables.SelectedRow = items.ToList().FindIndex(t => t.Table.Id == id);
        Follow(this, EventArgs.Empty);
    }

    /// <summary>Select rows as the user does.</summary>
    internal void SelectRows(params int[] chosen)
    {
        lines.UnselectAll();
        foreach (int row in chosen)
        {
            lines.SelectRow(row);
        }
    }

    /// <summary>Click a column header as the user does: the first click sorts up, the next one down.</summary>
    internal void SortBy(int column)
    {
        if (column < 0)
        {
            return;
        }
        sort = sort?.Column == column ? sort with { Descending = !sort.Descending } : new SortKey(column, false);
        Follow(this, EventArgs.Empty);
    }

    /// <summary>Type a value in a cell as the user does.</summary>
    internal void Type(int row, int column, string text)
    {
        message.Text = "";
        if (Doc is not { } doc || Models.Find(doc) is not { } model || row >= rows.Count)
        {
            return;
        }
        ShownRow line = rows[row].Row;
        if (column < line.Cells.Length && text == line.Cells[column])
        {
            // The cell was only left. It can show fewer digits than the value has.
            return;
        }
        if (column >= line.Keys.Length || line.Keys[column] is not { } key)
        {
            message.Text = $"{content?.Titles[column]} is worked out, so it cannot be typed.";
            source = null;
            return;
        }
        Try(() => model.EditAsAction("Change in table", TableTyping.Edits(model, line.Ids, key, text)));
    }

    /// <summary>Change a setting of the chosen table.</summary>
    internal void Change(string setting, JsonNode? value)
    {
        if (Chosen is { } table)
        {
            Change(table, setting, value);
        }
    }

    internal void New() => WithModel(model =>
    {
        Guid id = Guid.NewGuid();
        model.EditAsAction("New table", TableEdits.Add(id, []));
        Follow(this, EventArgs.Empty);
        Choose(id);
    });

    internal void Remove() => WithChosen((model, table) => model.EditAsAction("Remove table", TableEdits.Delete([table.Id])));

    internal void Place() => RunFor("_Table", id => TableCommand.Next = id);

    internal void Export() => RunFor("_TableExport", id => TableExportCommand.Next = id);

    /// <summary>Run a command for the chosen table.</summary>
    private void RunFor(string command, Action<Guid?> tell) => WithChosen((model, table) =>
    {
        if (Rhino.Commands.Command.InCommand())
        {
            message.Text = "Finish the command that is running first.";
            return;
        }
        try
        {
            tell(table.Id);
            RhinoApp.RunScript(model.Doc.RuntimeSerialNumber, command, false);
        }
        finally
        {
            // When the command did not start, a later one, perhaps in another file, must not use it.
            tell(null);
        }
    });

    /// <summary>Let a table that is not dynamic list the objects that are selected in the model, or leave them out.</summary>
    internal void Pick(bool add) => WithChosen((model, table) =>
    {
        if (table.Settings.Dynamic)
        {
            message.Text = "A dynamic table lists every object of the kinds of its style. Turn Dynamic off first.";
            return;
        }
        Guid[] chosen = [.. model.Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).Where(id => model.Get(id) is not null)];
        Guid[] objects = add ? [.. table.Settings.Objects.Union(chosen)] : [.. table.Settings.Objects.Except(chosen)];
        Change(table, "objects", Edits.Ids(objects));
    });

    private void ChooseFilters() => WithChosen((model, table) =>
    {
        TableSettings shown = table.Settings;
        using TableFilters dialog = new(model.Doc, table.Settings, StyleNames(model), settings =>
        {
            SetFilters(model, table, settings);
            shown = settings;
        });
        if (dialog.ShowModal(this) is { } chosen && !SameFilters(chosen, shown))
        {
            SetFilters(model, table, chosen);
        }
    });

    private static bool SameFilters(TableSettings a, TableSettings b) =>
        a.Levels.SequenceEqual(b.Levels) && a.Styles.SequenceEqual(b.Styles) && a.Layers.SequenceEqual(b.Layers);

    internal static void SetFilters(DocumentModel model, Table table, TableSettings settings) => model.EditAsAction("Table filters",
        TableEdits.Change([table.Id], "levels", Edits.Json(settings.Levels)),
        TableEdits.Change([table.Id], "styles", Edits.Json(settings.Styles)), TableEdits.Change([table.Id], "layers", Edits.Json(settings.Layers)));

    /// <summary>The styles that objects in the model have, to leave some out.</summary>
    private static string[] StyleNames(DocumentModel model) => [.. model.Objects.Values
        .Select(o => o.Record.Settings()["style"]?.GetValue<string>()).OfType<string>().Where(s => s.Length > 0).Distinct().Order()];

    private void Change(Table table, string setting, JsonNode? value)
    {
        if (isFollowing)
        {
            return;
        }
        WithModel(model =>
        {
            List<JsonObject> edits = [TableEdits.Change([table.Id], setting, value)];
            if (setting == "dynamic" && value?.GetValue<bool>() == false && content is not null)
            {
                // It keeps what it lists now, and the user adds and takes out from there.
                edits.Add(TableEdits.Change([table.Id], "objects", Edits.Ids(content.Rows.SelectMany(r => r.Ids))));
            }
            model.EditAsAction("Change table", [.. edits]);
        });
    }

    private void WithModel(Action<DocumentModel> action)
    {
        message.Text = "";
        if (Doc is { } doc)
        {
            Try(() => action(Models.For(doc)));
        }
    }

    private void WithChosen(Action<DocumentModel, Table> action) => WithModel(model =>
    {
        if (Chosen is { } table)
        {
            action(model, table);
        }
        else
        {
            message.Text = "Choose a table first.";
        }
    });

    private void Try(Action action)
    {
        Guard.Run(action, why => message.Text = why);
        source = null;
        Follow(this, EventArgs.Empty);
    }

    private void Show(DocumentModel model, Guid? chosen)
    {
        isFollowing = true;
        styleCell.DataStore = [.. model.StylesOf(ObjectKind.Table).Styles.Select(s => s.Name)];
        items.Clear();
        foreach (Table table in model.Tables.All)
        {
            items.Add(new TableItem(table, Change));
        }
        int index = items.ToList().FindIndex(t => t.Table.Id == chosen);
        tables.SelectedRow = index >= 0 ? index : items.Count > 0 ? 0 : -1;
        content = null;
        if (Chosen is { } now)
        {
            try
            {
                content = model.Tables.Content(model.Core, now.Id, sort);
            }
            catch (CoreException e)
            {
                message.Text = e.Message;
            }
        }
        filters.Text = Chosen?.Settings.IsFiltered == true ? "Filters (on)" : "Filters";
        ShowRows();
        isFollowing = false;
        Mark(selected);
    }

    private void ShowRows()
    {
        string[] titles = content?.Titles ?? [];
        if (!lines.Columns.Select(c => c.HeaderText).SequenceEqual(titles))
        {
            lines.Columns.Clear();
            for (int i = 0; i < titles.Length; i++)
            {
                int column = i;
                lines.Columns.Add(new GridColumn
                {
                    HeaderText = titles[i],
                    Editable = true,
                    Sortable = true,
                    DataCell = new TextBoxCell
                    {
                        Binding = Binding.Delegate<TableLine, string>(
                            r => column < r.Row.Cells.Length ? r.Row.Cells[column] : "",
                            (r, text) => Application.Instance.AsyncInvoke(() => Type(rows.IndexOf(r), column, text))),
                    },
                });
            }
        }
        rows.Clear();
        foreach (ShownRow row in content?.Rows ?? [])
        {
            rows.Add(new TableLine(row));
        }
        if (content?.Total is { } total)
        {
            // The last row is no objects, and nothing can be typed in it.
            rows.Add(new TableLine(new ShownRow([], total, new string?[total.Length])));
        }
        lines.DataStore = rows;
    }

    /// <summary>Select the rows of the objects that are selected, without selecting anything in the model.</summary>
    private void Mark(Guid[] objects)
    {
        isFollowing = true;
        HashSet<Guid> wanted = [.. objects];
        lines.UnselectAll();
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Row.Ids.Any(wanted.Contains))
            {
                lines.SelectRow(i);
            }
        }
        isFollowing = false;
    }

    /// <summary>Select the objects of the selected rows in the model.</summary>
    private void Highlight()
    {
        if (isFollowing || Doc is not { } doc || Rhino.Commands.Command.InCommand())
        {
            return;
        }
        Guid[] objects = [.. lines.SelectedRows.Where(i => i < rows.Count).SelectMany(i => rows[i].Row.Ids)];
        doc.Objects.UnselectAll();
        foreach (Guid id in objects)
        {
            doc.Objects.Select(id, true);
        }
        selected = [.. doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id)];
        doc.Views.Redraw();
    }

    /// <summary>Zoom the active view to the objects of the selected rows.</summary>
    internal void Zoom()
    {
        Highlight();
        if (Doc is not { } doc || doc.Views.ActiveView is not { } view)
        {
            return;
        }
        BoundingBox box = BoundingBox.Empty;
        foreach (RhinoObject item in doc.Objects.GetSelectedObjects(false, false))
        {
            box.Union(item.Geometry.GetBoundingBox(true));
        }
        if (box.IsValid)
        {
            box.Inflate(box.Diagonal.Length * 0.1);
            view.ActiveViewport.ZoomBoundingBox(box);
            view.Redraw();
        }
    }

    private void MakeTables()
    {
        tables.DataStore = items;
        tables.Columns.Add(new GridColumn
        {
            HeaderText = "Name", Editable = true, Width = 140, DataCell = new TextBoxCell { Binding = Binding.Property((TableItem t) => t.Name) },
        });
        tables.Columns.Add(new GridColumn
        {
            HeaderText = "Style", Editable = true, Width = 110,
            DataCell = styleCell,
        });
        tables.Columns.Add(new GridColumn
        {
            HeaderText = "Dynamic", Editable = true, Width = 60,
            DataCell = new CheckBoxCell { Binding = Binding.Property((TableItem t) => t.Dynamic).Convert(v => (bool?)v, v => v == true) },
        });
        tables.Columns.Add(new GridColumn
        {
            HeaderText = "", Width = 60, DataCell = new TextBoxCell { Binding = Binding.Property((TableItem t) => t.Filtered) },
        });
        tables.SelectionChanged += (_, _) =>
        {
            if (!isFollowing)
            {
                sort = null;
                Follow(this, EventArgs.Empty);
            }
        };
    }
}
