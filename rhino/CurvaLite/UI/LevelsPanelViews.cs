using CurvaLite.Commands;
using CurvaLite.Display;
using Eto.Forms;
using Rhino;
using Rhino.Display;

namespace CurvaLite.UI;

/// <summary>The parts of the levels panel for the view: floor and ceiling plans, the plan as a drawing, all views and level states.</summary>
public sealed partial class LevelsPanel
{
    private readonly ToggleButton allViews = new()
    {
        Text = "Same in all views",
        ToolTip = "Hiding levels in one model view does the same in all others. Ceiling views are left out.",
    };

    /// <summary>Align the active view as the floor plan of the selected level: from above, with the cut on. Nothing else changes.</summary>
    internal void AlignFloorPlan() => WithLevel((doc, view, level) => LevelViews.MakePlan(doc, view, level, false, false));

    /// <summary>Make the active view the floor plan of the selected level, with hidden lines and zoomed to its building.</summary>
    internal void SetFloorPlan() => WithLevel((doc, view, level) => LevelViews.MakePlan(doc, view, level, false, true));

    /// <summary>Align the active view as the ceiling plan of the selected level.</summary>
    internal void AlignCeilingPlan() => WithLevel((doc, view, level) => LevelViews.MakePlan(doc, view, level, true, false));

    /// <summary>Make the active view the ceiling plan of the selected level.</summary>
    internal void SetCeilingPlan() => WithLevel((doc, view, level) => LevelViews.MakePlan(doc, view, level, true, true));

    /// <summary>Start the plan drawing of the selected level. The level is made the current one of the view first, as the command takes that one.</summary>
    internal void InsertPlanDrawing(bool isCeiling)
    {
        if (Chosen?.Place is not { } level)
        {
            message.Text = "Select a level first.";
            return;
        }
        WithView((doc, view) => LevelViews.MakeCurrent(doc, view, level));
        PlanDrawingCommand.StartAsCeiling = isCeiling;
        RhinoApp.RunScript("_-PlanDrawing", false);
    }

    /// <summary>
    /// Show or hide the reference plan of the selected level in the active view. Its sub-levels are set with it. Several can be on.
    /// With the switch for all views on, the other views follow.
    /// </summary>
    internal void ToggleReference() => WithLevel((doc, view, level) =>
    {
        Guid[] set = [level.Id, .. LevelActions.SubLevels(doc, level.Id)];
        ReferencePlans.Set(view, set, !ReferencePlans.Of(view).Contains(level.Id));
        LevelViews.Spread(doc, view);
        doc.Views.Redraw();
    });

    /// <summary>Switch hiding in all views on or off.</summary>
    internal void ToggleAllViews() => WithView((doc, view) =>
    {
        LevelStates.SetForAllViews(doc, !LevelStates.IsForAllViews(doc), view);
        ShowAllViews();
    });

    private void ShowAllViews() => allViews.Checked = Doc is { } doc && LevelStates.IsForAllViews(doc);

    /// <summary>Show the outlines of all buildings all the time, or only that of the selected one.</summary>
    internal void ToggleOutlines(bool isOn)
    {
        if (Doc is { } doc)
        {
            Try(() => BuildingOutlines.ShowAll(doc, isOn));
            doc.Views.Redraw();
        }
    }

    /// <summary>Open the small window of level states.</summary>
    internal void OpenStates()
    {
        if (Doc is not { } doc)
        {
            return;
        }
        using LevelStatesDialog dialog = new(doc);
        dialog.ShowModal(this);
        Follow(this, EventArgs.Empty);
    }
}

/// <summary>The level states: a list with New, Load and Delete. Load and Delete are grey until a state is selected.</summary>
internal sealed class LevelStatesDialog : Dialog
{
    private readonly RhinoDoc doc;
    private readonly ListBox list = new() { Size = new Eto.Drawing.Size(220, 160) };
    private readonly Button load = ButtonRow.Button("Load", () => { }, "Give the active view what the state hides");
    private readonly Button delete = ButtonRow.Button("Delete", () => { }, "Remove the state. No view changes");
    private readonly TextBox name = new();
    private readonly Label message = new() { Wrap = WrapMode.Word };

    public LevelStatesDialog(RhinoDoc doc)
    {
        this.doc = doc;
        Title = "Level states";
        Padding = new Eto.Drawing.Padding(10);
        Button add = ButtonRow.Button("New", New, "Keep what the active view hides now, as a new state");
        load.Click += (_, _) => LoadChosen();
        delete.Click += (_, _) => Delete();
        list.SelectedIndexChanged += (_, _) => Selected();
        list.MouseDoubleClick += (_, _) => LoadChosen();
        name.LostFocus += (_, _) => Rename();
        Content = new TableLayout(
            new TableRow(list) { ScaleHeight = true },
            new TableRow(name),
            ButtonRow.Of(add, load, delete),
            message)
        { Spacing = new Eto.Drawing.Size(6, 6) };
        Fill(null);
    }

    /// <summary>The names, for tests.</summary>
    internal IReadOnlyList<string> Names => [.. list.Items.Select(i => i.Text)];

    /// <summary>Whether Load and Delete can be used now, for tests.</summary>
    internal bool CanUse => load.Enabled && delete.Enabled;

    internal string Message => message.Text;

    internal void Select(string state) => list.SelectedIndex = list.Items.ToList().FindIndex(i => i.Text == state);

    internal void New()
    {
        LevelState? made = null;
        if (doc.Views.ActiveView is { } view)
        {
            _ = Guard.Run(() => made = LevelStates.New(doc, view.ActiveViewport), why => message.Text = why);
        }
        if (made is null)
        {
            return;
        }
        Fill(made.Name);
        // The name is open for typing at once.
        name.Focus();
        name.SelectAll();
    }

    internal void LoadChosen()
    {
        if (State() is { } state && doc.Views.ActiveView is { } view)
        {
            Guard.Run(() =>
            {
                LevelViews.Load(doc, view.ActiveViewport, state);
                view.Redraw();
            }, why => message.Text = why);
        }
    }

    internal void Delete()
    {
        if (State() is { } state)
        {
            if (Guard.Run(() => LevelStates.Delete(doc, state.Name), why => message.Text = why))
            {
                Fill(null);
            }
        }
    }

    internal void Rename()
    {
        if (State() is { } state && name.Text.Trim() != state.Name)
        {
            string to = name.Text.Trim();
            if (Guard.Run(() => LevelStates.Rename(doc, state.Name, to), why => message.Text = why))
            {
                Fill(to);
            }
            else
            {
                name.Text = state.Name;
            }
        }
    }

    /// <summary>Type a new name for the chosen state, for tests.</summary>
    internal void Type(string text)
    {
        name.Text = text;
        Rename();
    }

    private LevelState? State() => list.SelectedIndex >= 0 ? LevelStates.All(doc).ElementAtOrDefault(list.SelectedIndex) : null;

    private void Selected()
    {
        bool isOn = list.SelectedIndex >= 0;
        (load.Enabled, delete.Enabled) = (isOn, isOn);
        name.Enabled = isOn;
        name.Text = State()?.Name ?? "";
    }

    private void Fill(string? selected)
    {
        if (LevelStates.Unreadable(doc))
        {
            message.Text = LevelStates.CannotRead;
        }
        list.Items.Clear();
        list.Items.AddRange(LevelStates.All(doc).Select(s => new ListItem { Text = s.Name }));
        Select(selected ?? "");
        Selected();
    }
}
