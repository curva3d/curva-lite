using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.Display;

namespace CurvaLite.UI;

/// <summary>The panel with the buildings and levels of the document, and what the active view does with them.</summary>
[Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a10")]
public sealed class LevelsPanel : Panel
{
    /// <summary>What the rows were made from. When it is another one, they are made again.</summary>
    private sealed record Source(uint Doc, UnitSystem Unit, FileLevels? Levels, Guid? Current, Guid? Cut);

    private readonly GridView grid = new() { AllowMultipleSelection = false, ShowHeader = true };
    private readonly ObservableCollection<LevelRow> rows = [];
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 48 };
    private readonly ToggleButton cut = new()
    {
        Text = "Cut plane",
        ToolTip = "Hide everything above the cut plane of the selected level in the active view",
    };

    private Source? source;

    /// <summary>Make the panel. Rhino does this when it is shown.</summary>
    public LevelsPanel()
    {
        MakeGrid();
        cut.Click += (_, _) => ToggleCut();
        Content = new TableLayout(
            ButtonRow.Of(
                ButtonRow.Button("New building", AddBuilding), ButtonRow.Button("New level", AddLevel),
                ButtonRow.Button("Delete", Delete, "Take the selected row out of the list. Objects in the model stay.")),
            ButtonRow.Of(
                cut, ButtonRow.Button("Floor plan", ShowPlan, "Make the active view a top view, cut at the selected level")),
            new TableRow(grid) { ScaleHeight = true },
            message)
        { Spacing = new Size(6, 6), Padding = new Padding(8) };
        Load += (_, _) =>
        {
            RhinoApp.Idle += Follow;
            Follow(this, EventArgs.Empty);
        };
        UnLoad += (_, _) => RhinoApp.Idle -= Follow;
    }

    /// <summary>What the panel shows, for tests.</summary>
    internal IReadOnlyList<LevelRow> Rows => rows;

    /// <summary>What the panel says below the list, for tests.</summary>
    internal string Message => message.Text;

    private static RhinoDoc? Doc => RhinoDoc.ActiveDoc;

    private LevelRow? Chosen => grid.SelectedItem as LevelRow;

    /// <summary>Show the list again when something else changed it, such as undo or another view.</summary>
    internal void Follow(object? sender, EventArgs e)
    {
        if (Doc is not { } doc)
        {
            return;
        }
        RhinoViewport? view = doc.Views.ActiveView?.ActiveViewport;
        FileLevels? levels = LevelStore.Find(doc);
        Source now = new(doc.RuntimeSerialNumber, doc.ModelUnitSystem, levels,
            view is null ? null : LevelViews.Current(doc, view)?.Id, view is null ? null : LevelViews.Cut(doc, view)?.Id);
        if (now == source)
        {
            return;
        }
        bool isOther = source?.Doc != now.Doc || source.Levels != levels;
        source = now;
        Show(doc, Chosen?.Id);
        if (isOther)
        {
            Try(() => message.Text = LevelStore.Of(doc).Note ?? "");
        }
    }

    /// <summary>Select a row. When it is gone, select the first level.</summary>
    internal void Select(Guid id)
    {
        int index = rows.ToList().FindIndex(r => r.Id == id);
        grid.SelectedRow = index >= 0 ? index : Math.Min(1, rows.Count - 1);
    }

    internal void AddBuilding() => Add(LevelEdits.AddBuilding);

    internal void AddLevel()
    {
        if (Chosen is { } row)
        {
            Add(id => LevelEdits.AddLevel(id, row.Building.Id));
        }
    }

    internal void Delete()
    {
        if (Chosen is { } row)
        {
            Edit(row.Level is null ? LevelEdits.DeleteBuilding(row.Id) : LevelEdits.DeleteLevel(row.Id));
        }
    }

    /// <summary>Make a level the current one of the active view.</summary>
    internal void MakeCurrent(LevelRow row)
    {
        if (row.Place is { } place)
        {
            WithView((doc, view) => LevelViews.MakeCurrent(doc, view, place));
        }
    }

    internal void ToggleCut() => WithLevel((doc, view, level) =>
        LevelViews.SetCut(view, LevelViews.Cut(doc, view)?.Id == level.Id ? null : level.Id));

    internal void ShowPlan() => WithLevel(LevelViews.MakePlan);

    private void WithLevel(Action<RhinoDoc, RhinoViewport, LevelPlace> action)
    {
        if (Chosen?.Place is { } level)
        {
            WithView((doc, view) => action(doc, view, level));
        }
        else
        {
            message.Text = "Select a level first.";
        }
        ShowCut();
    }

    private void WithView(Action<RhinoDoc, RhinoViewport> action)
    {
        message.Text = "";
        if (Doc is not { Views.ActiveView: { } view } doc)
        {
            return;
        }
        if (view is RhinoPageView { PageIsActive: true })
        {
            message.Text = "Choose a view of the model first. This is a layout.";
            return;
        }
        action(doc, view.ActiveViewport);
        view.Redraw();
        Follow(this, EventArgs.Empty);
    }

    private void Add(Func<Guid, JsonObject> edit)
    {
        Guid id = Guid.NewGuid();
        if (Edit(edit(id)))
        {
            Select(id);
        }
    }

    /// <summary>A cell was typed in.</summary>
    private void Change(LevelRow row, string what, JsonNode? value)
    {
        if (value is null)
        {
            message.Text = "That is not a length.";
        }
        else if (row.Level is not null || what is "name" or "elevation")
        {
            Edit(row.Level is null ? LevelEdits.ChangeBuilding(row.Id, what, value) : LevelEdits.ChangeLevel(row.Id, what, value));
        }
        // The grid is still busy with the cell, which must show what is in the list now.
        Application.Instance.AsyncInvoke(() =>
        {
            if (Doc is { } doc)
            {
                Show(doc, row.Id);
            }
        });
    }

    private bool Edit(JsonObject edit) => Doc is { } doc && Try(() =>
    {
        LevelStore.Edit(doc, edit);
        Follow(this, EventArgs.Empty);
    });

    private bool Try(Action action)
    {
        message.Text = "";
        try
        {
            action();
            return true;
        }
        catch (CoreException e)
        {
            message.Text = e.Message;
            return false;
        }
    }

    private void Show(RhinoDoc doc, Guid? selected)
    {
        rows.Clear();
        FileLevels? levels = source?.Levels;
        foreach (Building building in levels?.List.Buildings ?? [])
        {
            rows.Add(new LevelRow(building, null, null, false, doc, Change));
            foreach (Level level in building.Levels)
            {
                rows.Add(new LevelRow(building, level, levels!.Place(level.Id), level.Id == source?.Current, doc, Change));
            }
        }
        Select(selected ?? source?.Current ?? Guid.Empty);
        ShowCut();
    }

    private void ShowCut() => cut.Checked = Chosen?.Place is { } level && level.Id == source?.Cut;

    private void MakeGrid()
    {
        grid.DataStore = rows;
        GridColumn Column(string title, Cell cell, int width, bool isEditable = true) =>
            new() { HeaderText = title, DataCell = cell, Editable = isEditable, Width = width, Sortable = false };
        TextBoxCell Text(System.Linq.Expressions.Expression<Func<LevelRow, string>> value) => new() { Binding = Binding.Property(value) };
        grid.Columns.Add(Column("Name", Text(r => r.Name), 130));
        grid.Columns.Add(Column("Current", Text(r => r.Current), 55, false));
        grid.Columns.Add(Column("Elevation", Text(r => r.Elevation), 75));
        grid.Columns.Add(Column("Height", Text(r => r.Height), 75));
        grid.Columns.Add(Column("Cut plane height", Text(r => r.CutPlaneHeight), 105));
        grid.SelectionChanged += (_, _) => ShowCut();
        grid.CellFormatting += (_, e) =>
        {
            if (e.Item is LevelRow { Level: null })
            {
                e.Font = SystemFonts.Bold();
            }
        };
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.Item is LevelRow row)
            {
                // A double-click also starts typing in the cell.
                grid.CancelEdit();
                MakeCurrent(row);
            }
        };
    }
}
