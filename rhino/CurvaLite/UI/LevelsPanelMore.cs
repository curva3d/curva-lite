using CurvaLite.Display;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The parts of the levels panel that came with several levels, sub-levels, copies and boundaries.</summary>
public sealed partial class LevelsPanel
{
    /// <summary>Selects these rows, as a click with Ctrl does.</summary>
    internal void SelectRows(IEnumerable<Guid> ids) =>
        grid.SelectedRows = rows.Select((r, i) => (r, i)).Where(p => ids.Contains(p.r.Id)).Select(p => p.i).ToList();

    /// <summary>The rows that are selected, in the order of the list.</summary>
    internal IEnumerable<LevelRow> Selected => grid.SelectedItems.OfType<LevelRow>().Where(r => !r.IsSurroundings).OrderBy(r => rows.IndexOf(r));

    /// <summary>
    /// A switch of one of several selected rows is set for all of them, in one step. Without more rows it is left to the caller.
    /// </summary>
    private bool ChangeSelected(LevelRow row, string what, JsonNode? value)
    {
        LevelRow[] levels = [.. Selected.Where(r => r.Level is not null)];
        if (levels.Length < 2 || !levels.Contains(row) || value is null)
        {
            return false;
        }
        bool isOn = value.GetValue<bool>();
        if (what == "visible")
        {
            WithView((doc, view) =>
            {
                foreach (LevelRow r in levels)
                {
                    LevelViews.Edit(doc, view, isOn ? ViewEdits.Show(r.Id) : ViewEdits.Hide(r.Id));
                }
            });
        }
        else
        {
            Edit(levels.Select(r => LevelEdits.ChangeLevel(r.Id, "linked", isOn)));
        }
        return true;
    }

    /// <summary>Open the window for several levels. For a level, they are sub-levels of it.</summary>
    internal void AddLevels()
    {
        if (Chosen is not { } row || Doc is not { } doc)
        {
            message.Text = "Select a building first.";
            return;
        }
        AddLevelsWindow window = new(doc, source!.Levels!.List,
            new AddLevelsWindowValues(row.Building.Id, row.Level?.Id));
        if (window.ShowModal(this) && window.Values is { } values)
        {
            AddLevelsWith(values);
        }
    }

    /// <summary>Add the levels that the window says, in one step.</summary>
    internal void AddLevelsWith(AddLevelsWindowValues values) => Run(doc => LevelActions.AddLevels(doc, values), values.Parent ?? values.Building);

    internal void AddSubLevel()
    {
        if (Chosen is { Level: { } level })
        {
            Run(doc => LevelActions.AddSubLevel(doc, level.Id), level.Id);
        }
        else
        {
            message.Text = "Select a level first.";
        }
    }

    internal void Duplicate()
    {
        if (Chosen is not { } row)
        {
            return;
        }
        Guid copy = Guid.Empty;
        Run(doc => copy = row.Level is { } level ? LevelActions.DuplicateLevel(doc, level.Id) : LevelActions.DuplicateBuilding(doc, row.Building.Id), row.Id);
        if (copy != Guid.Empty)
        {
            Select(copy);
        }
    }

    internal void ShowBuilding()
    {
        if (Chosen is { } row)
        {
            WithView((doc, view) => LevelViews.Edit(doc, view, ViewEdits.ShowBuilding(row.Building.Id)));
        }
    }

    internal void IsolateBuilding()
    {
        if (Chosen is { } row)
        {
            WithView((doc, view) => LevelViews.Edit(doc, view, ViewEdits.IsolateBuilding(row.Building.Id)));
        }
    }

    /// <summary>Hide or show what is outside the boundaries, in the active view.</summary>
    internal void ToggleOutside()
    {
        WithView((doc, view) => LevelViews.Edit(doc, view, ViewEdits.Environment(LevelViews.IsOutsideHidden(view))));
        ShowCut();
    }

    /// <summary>Draw the outline of the selected building in the model.</summary>
    internal void ExtractBoundary()
    {
        if (Chosen is { } row)
        {
            Run(doc => LevelActions.ExtractBoundary(doc, row.Building.Id), row.Id);
        }
    }

    /// <summary>Take the outline of the selected building away.</summary>
    internal void RemoveBoundary()
    {
        if (Chosen is { } row)
        {
            Run(doc => LevelActions.SetBoundary(doc, row.Building.Id, null), row.Id);
        }
    }

    /// <summary>Ask for the outline of the selected building on the command line.</summary>
    internal void SetBoundary()
    {
        if (Chosen is { } row)
        {
            LevelActions.PendingBuilding = row.Building.Id;
            RhinoApp.RunScript("_BuildingBoundary", false);
        }
    }

    private void Run(Action<RhinoDoc> action, Guid select)
    {
        if (Doc is { } doc && Try(() =>
        {
            action(doc);
            Follow(this, EventArgs.Empty);
        }))
        {
            Select(select);
        }
    }

    /// <summary>The menu of a right click: what fits the row that it is on.</summary>
    private void MakeMenu()
    {
        ContextMenu menu = new();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            // An entry that cannot be used now is grey, not left out, as in VisualARQ 3.2.
            void Entry(string text, Action action, bool isOn = true) =>
                menu.Items.Add(new ButtonMenuItem((_, _) => action()) { Text = text, Enabled = isOn });
            Entry("Show all", ShowAll);
            menu.Items.Add(new CheckMenuItem { Text = "Show outlines", Checked = Doc is { } d && BuildingOutlines.ShowsAll(d) }.With(item => item.CheckedChanged += (_, _) => ToggleOutlines(item.Checked)));
            switch (Chosen)
            {
                case { Level: null } row:
                    bool hasBoundary = row.Building.Boundary is { Length: > 0 };
                    Entry("Show building", ShowBuilding);
                    Entry("Isolate building", IsolateBuilding, hasBoundary);
                    Entry("Set boundary", SetBoundary);
                    Entry("Extract boundary", ExtractBoundary, hasBoundary);
                    Entry("Remove boundary", RemoveBoundary, hasBoundary);
                    Entry("Duplicate", Duplicate);
                    Entry("Add level", AddLevel);
                    Entry("Add levels", AddLevels);
                    Entry("Delete", Delete);
                    break;
                case { Level: not null }:
                    Entry("Isolate", Isolate);
                    Entry("Reference plan", ToggleReference);
                    Entry("Align floor plan", AlignFloorPlan);
                    Entry("Set floor plan", SetFloorPlan);
                    Entry("Align ceiling plan", AlignCeilingPlan);
                    Entry("Set ceiling plan", SetCeilingPlan);
                    Entry("Insert plan drawing", () => InsertPlanDrawing(false));
                    Entry("Insert ceiling plan drawing", () => InsertPlanDrawing(true));
                    Entry("Duplicate", Duplicate);
                    Entry("Add sub-level", AddSubLevel);
                    Entry("Add sub-levels", AddLevels);
                    Entry("Delete", Delete);
                    break;
            }
        };
        grid.ContextMenu = menu;
    }
}
