using CurvaLite.Display;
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
public sealed partial class LevelsPanel : Panel
{
    /// <summary>What the rows were made from. When it is another one, they are made again.</summary>
    private sealed record Source(uint Doc, UnitSystem Unit, FileLevels? Levels, Guid? Current, Guid? Cut, string? Hidden, bool IsOutsideHidden = false);

    private readonly GridView grid = new() { AllowMultipleSelection = true, ShowHeader = true };
    private readonly ObservableCollection<LevelRow> rows = [];
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 48 };
    private readonly ToggleButton cut = new()
    {
        Text = "Cut plane",
        ToolTip = "Hide everything above the cut plane of the selected level in the active view",
    };

    private readonly ToggleButton outside = new()
    {
        Text = "Hide outside",
        ToolTip = "Hide what is outside the boundaries of all buildings in the active view",
    };

    private readonly ToggleButton fromZero = new()
    {
        Text = "From zero",
        ToolTip = "Show elevations from zero in the model, or from the building. Nothing moves.",
    };

    private Source? source;

    /// <summary>Make the panel. Rhino does this when it is shown.</summary>
    public LevelsPanel()
    {
        MakeGrid();
        cut.Click += (_, _) => ToggleCut();
        allViews.Click += (_, _) => ToggleAllViews();
        outside.Click += (_, _) => ToggleOutside();
        fromZero.Click += (_, _) =>
        {
            if (Doc is { } doc)
            {
                Try(() => ElevationBase.Set(doc, fromZero.Checked == true));
                Follow(this, EventArgs.Empty);
            }
        };
        MakeMenu();
        Content = new FittingPage(new TableLayout(
            ButtonRow.Flow(
                ButtonRow.Button("New building", AddBuilding), ButtonRow.Button("New level", AddLevel),
                ButtonRow.Button("Delete", Delete, "Take the selected row out of the list. Objects in the model stay.")),
            ButtonRow.Flow(
                ButtonRow.Button("Add levels", AddLevels, "Add several levels at once to the selected building"),
                ButtonRow.Button("Sub-level", AddSubLevel, "Add a sub-level inside the selected level"),
                ButtonRow.Button("Duplicate", Duplicate, "Copy the selected building or level. Objects are not copied."),
                ButtonRow.Button("Show building", ShowBuilding, "Show all levels of the selected building in the active view"),
                ButtonRow.Button("Isolate building", IsolateBuilding, "Show only the selected building in the active view. It needs a boundary."),
                ButtonRow.Button("Boundary", SetBoundary, "Set the outline of the selected building"),
                outside, fromZero, allViews, ButtonRow.Button("States…", OpenStates, "Keep what the active view hides under a name, and bring it back")),
            ButtonRow.Flow(
                cut, ButtonRow.Button("Align floor plan", AlignFloorPlan, "Turn the active view to look from above at the selected level, with its cut on. Nothing else changes."),
                ButtonRow.Button("Set floor plan", SetFloorPlan, "Make the active view a floor plan of the selected level: hidden lines, zoomed to its building"),
                ButtonRow.Button("Align ceiling plan", AlignCeilingPlan, "Turn the active view to look up at the ceiling of the selected level, with its cut on"),
                ButtonRow.Button("Set ceiling plan", SetCeilingPlan, "Make the active view a ceiling plan of the selected level"),
                ButtonRow.Button("Plan drawing", () => InsertPlanDrawing(false), "Draw the floor plan of the selected level"),
                ButtonRow.Button("Ceiling drawing", () => InsertPlanDrawing(true), "Draw the ceiling plan of the selected level"),
                ButtonRow.Button("Isolate", Isolate, "Show only the selected level in the active view, and make it current"),
                ButtonRow.Button("Show all", ShowAll, "Show every level in the active view, without a cut"),
                ButtonRow.Button("Set construction plane", SetPlane, "Put the construction plane of the active view on the selected level. Nothing else changes.")),
            new TableRow(grid) { ScaleHeight = true },
            message)
        { Spacing = new Size(6, 6), Padding = new Padding(8) }, 260);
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

    private LevelRow? Chosen => grid.SelectedItem is LevelRow { IsSurroundings: false } row ? row : null;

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
            view is null ? null : LevelViews.Current(doc, view)?.Id, view is null ? null : LevelViews.Cut(doc, view)?.Id,
            view is null ? null : LevelViews.HiddenText(view), view is not null && LevelViews.IsOutsideHidden(view));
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
        grid.SelectedRow = index >= 0 ? index : Math.Max(0, rows.ToList().FindIndex(r => r.Level is not null));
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
        LevelRow[] chosen = [.. Selected];
        if (chosen.Length > 1 && Doc is { } doc)
        {
            // A building takes its levels along, so its levels are not deleted twice.
            JsonObject[] edits = [.. chosen.Where(r => r.Level is null || !chosen.Any(b => b.Level is null && b.Building.Id == r.Building.Id))
                .Select(r => r.Level is null ? LevelEdits.DeleteBuilding(r.Id) : LevelEdits.DeleteLevel(r.Id))];
            Try(() =>
            {
                LevelStore.Edit(doc, edits);
                Follow(this, EventArgs.Empty);
            });
        }
        else if (Chosen is { } row)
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

    internal void ShowPlan() => SetFloorPlan();

    internal void SetPlane() => WithLevel((doc, view, level) => LevelViews.SetPlane(doc, view, level));

    /// <summary>Show only the selected level.</summary>
    internal void Isolate() => WithLevel((doc, view, level) => LevelViews.Edit(doc, view, ViewEdits.Isolate(level.Id)));

    internal void ShowAll() => WithView((doc, view) => LevelViews.Edit(doc, view, ViewEdits.ShowAll()));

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
        if (Try(() => action(doc, view.ActiveViewport)))
        {
            view.Redraw();
            Follow(this, EventArgs.Empty);
        }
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
        if (what is "visible" or "linked" && ChangeSelected(row, what, value))
        {
            return;
        }
        if (value is null)
        {
            message.Text = "That is not a length.";
        }
        else if (what == "visible" && row.IsSurroundings)
        {
            WithView((doc, view) => LevelViews.Edit(doc, view, ViewEdits.Environment(value.GetValue<bool>())));
        }
        else if (what == "visible")
        {
            WithView((doc, view) => LevelViews.Edit(doc, view, value.GetValue<bool>() ? ViewEdits.Show(row.Id) : ViewEdits.Hide(row.Id)));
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

    private bool Edit(IEnumerable<JsonObject> edits) => Doc is { } doc && Try(() =>
    {
        LevelStore.Edit(doc, edits);
        Follow(this, EventArgs.Empty);
    });

    private bool Edit(JsonObject edit) => Doc is { } doc && Try(() =>
    {
        LevelStore.Edit(doc, edit);
        Follow(this, EventArgs.Empty);
    });

    private bool Try(Action action)
    {
        message.Text = "";
        return Guard.Run(action, why => message.Text = why);
    }

    private void Show(RhinoDoc doc, Guid? selected)
    {
        rows.Clear();
        RhinoViewport? view = doc.Views.ActiveView?.ActiveViewport;
        FileLevels? levels = source?.Levels;
        if (levels?.List.Buildings.Any(b => b.Boundary is { Length: > 0 }) == true && levels.List.Buildings[0] is { } first)
        {
            rows.Add(new LevelRow(first, null, null, false, view is not null && LevelViews.IsOutsideHidden(view), doc, Change, true));
        }
        foreach (Building building in levels?.List.Buildings ?? [])
        {
            rows.Add(new LevelRow(building, null, null, false, false, doc, Change));
            foreach (Level level in building.Levels)
            {
                bool isHidden = view is not null && LevelViews.IsHidden(view, level.Id);
                rows.Add(new LevelRow(building, level, levels!.Place(level.Id), level.Id == source?.Current, isHidden, doc, Change));
            }
        }
        Select(selected ?? source?.Current ?? Guid.Empty);
        ShowCut();
    }

    private void ShowCut()
    {
        BuildingOutlines.Chosen = Chosen is { Level: null } building ? building.Building.Id : null;
        cut.Checked = Chosen?.Place is { } level && level.Id == source?.Cut;
        fromZero.Checked = Doc is not { } fz || ElevationBase.IsFromZero(fz);
        outside.Checked = Doc?.Views.ActiveView is { } active && LevelViews.IsOutsideHidden(active.ActiveViewport);
        ShowAllViews();
    }

    /// <summary>A cell with a check box, and an empty one where there is no switch. Eto's own cell shows a filled box there.</summary>
    internal static CustomCell Switch(Func<LevelRow, bool?> get, Action<LevelRow, bool?> set) => new()
    {
        CreateCell = _ =>
        {
            CheckBox box = new();
            box.CheckedChanged += (_, _) =>
            {
                if (box.Tag is LevelRow row)
                {
                    set(row, box.Checked);
                }
            };
            return box;
        },
        ConfigureCell = (e, control) => Show((CheckBox)control, e.Item as LevelRow, get),
    };

    /// <summary>Show the switch of a row. The grid uses a check box again for other rows.</summary>
    internal static void Show(CheckBox box, LevelRow? row, Func<LevelRow, bool?> get)
    {
        bool? isOn = row is null ? null : get(row);
        box.Tag = null;
        box.Visible = isOn is not null;
        box.Checked = isOn == true;
        box.Tag = row;
    }

    private void MakeGrid()
    {
        grid.DataStore = rows;
        GridColumn Column(string title, Cell cell, int width, bool isEditable = true) =>
            new() { HeaderText = title, DataCell = cell, Editable = isEditable, Width = width, Sortable = false };
        TextBoxCell Text(System.Linq.Expressions.Expression<Func<LevelRow, string>> value) => new() { Binding = Binding.Property(value) };
        grid.Columns.Add(Column("Name", Text(r => r.Name), 130));
        grid.Columns.Add(Column("Current", Text(r => r.Current), 55, false));
        grid.Columns.Add(Column("Visible", Switch(r => r.Visible, (r, isOn) => r.Visible = isOn), 50));
        grid.Columns.Add(Column("Linked", Switch(r => r.Linked, (r, isOn) => r.Linked = isOn), 50));
        grid.Columns.Add(Column("Elevation", Text(r => r.Elevation), 75));
        grid.Columns.Add(Column("Height", Text(r => r.Height), 75));
        grid.Columns.Add(Column("Cut plane height", Text(r => r.CutPlaneHeight), 105));
        grid.Columns.Add(Column("Top offset", Text(r => r.TopOffset), 75));
        grid.Columns.Add(Column("Bottom offset", Text(r => r.BottomOffset), 85));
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
