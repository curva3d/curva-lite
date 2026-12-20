using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The parts of the levels panel that came with several levels, sub-levels, copies and boundaries.</summary>
public sealed partial class LevelsPanel
{
    /// <summary>Open the window for several levels. For a level, they are sub-levels of it.</summary>
    internal void AddLevels()
    {
        if (Chosen is not { } row || Doc is not { } doc)
        {
            message.Text = "Select a building first.";
            return;
        }
        AddLevelsWindow window = new(doc, source!.Levels!.List,
            new AddLevelsWindowValues(row.Building.Id, row.Level?.Id, 1, row.Level is null ? "Floor %<startNumber>%" : "Sub-level %<startNumber>%"));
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
            void Entry(string text, Action action) => menu.Items.Add(new ButtonMenuItem((_, _) => action()) { Text = text });
            Entry("Show all", ShowAll);
            switch (Chosen)
            {
                case { Level: null }:
                    Entry("Show building", ShowBuilding);
                    Entry("Add level", AddLevel);
                    Entry("Add levels", AddLevels);
                    Entry("Duplicate", Duplicate);
                    Entry("Isolate building", IsolateBuilding);
                    Entry("Delete", Delete);
                    break;
                case { Level: not null }:
                    Entry("Isolate", Isolate);
                    Entry("Add sub-level", AddSubLevel);
                    Entry("Duplicate", Duplicate);
                    Entry("Delete", Delete);
                    break;
            }
        };
        grid.ContextMenu = menu;
    }
}
