using CurvaLite.Commands;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The right-click menu of the rows of a table, and a double-click on an empty place.</summary>
public sealed partial class TablesPanel
{
    private readonly ButtonMenuItem addObjects = new() { Text = "Add objects" };
    private readonly ButtonMenuItem removeObjects = new() { Text = "Remove objects" };

    private void MakeMenu()
    {
        addObjects.Click += (_, _) => Pick(true);
        removeObjects.Click += (_, _) => Pick(false);
        ContextMenu menu = new();
        menu.Items.Add(new ButtonMenuItem(Click(Place)) { Text = "Insert table" });
        menu.Items.Add(new ButtonMenuItem(Click(Export)) { Text = "Export" });
        menu.Items.Add(addObjects);
        menu.Items.Add(removeObjects);
        menu.Items.Add(new ButtonMenuItem(Click(Zoom)) { Text = "Zoom to its objects" });
        menu.Items.Add(new ButtonMenuItem(Click(SelectRowObjects)) { Text = "Select its objects" });
        menu.Items.Add(new ButtonMenuItem(Click(UnselectRowObjects)) { Text = "Unselect its objects" });
        menu.Items.Add(new ButtonMenuItem(Click(ClearSelection)) { Text = "Clear the selection" });
        menu.Items.Add(new ButtonMenuItem(Click(EditStyle)) { Text = "Edit the table style" });
        // Add and remove are off for a dynamic table.
        menu.Opening += (_, _) => RefreshMenu();
        lines.ContextMenu = menu;
        // A double-click where there is no row clears the selection.
        lines.MouseDoubleClick += (_, e) =>
        {
            if (lines.GetCellAt(e.Location).RowIndex < 0)
            {
                ClearSelection();
            }
        };
    }

    private void RefreshMenu() => addObjects.Enabled = removeObjects.Enabled = Chosen?.Settings.Dynamic == false;

    private static EventHandler<EventArgs> Click(Action action) => (_, _) => action();

    /// <summary>The state of the menu, for tests.</summary>
    internal (bool CanAdd, bool CanRemove) MenuState()
    {
        RefreshMenu();
        return (addObjects.Enabled, removeObjects.Enabled);
    }

    /// <summary>The texts of the items of the menu, for tests.</summary>
    internal string[] MenuItems => [.. lines.ContextMenu.Items.Select(i => i.Text)];

    /// <summary>Select the objects of the selected rows in the model.</summary>
    internal void SelectRowObjects() => Highlight();

    /// <summary>Take the objects of the selected rows out of the selection of the model.</summary>
    internal void UnselectRowObjects()
    {
        if (Doc is not { } doc)
        {
            return;
        }
        foreach (Guid id in lines.SelectedRows.Where(i => i < rows.Count).SelectMany(i => rows[i].Row.Ids))
        {
            doc.Objects.Select(id, false);
        }
        selected = [.. doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id)];
        doc.Views.Redraw();
    }

    /// <summary>Select nothing, in the rows and in the model.</summary>
    internal void ClearSelection()
    {
        isFollowing = true;
        lines.UnselectAll();
        isFollowing = false;
        if (Doc is { } doc)
        {
            doc.Objects.UnselectAll();
            selected = [];
            doc.Views.Redraw();
        }
    }

    /// <summary>Open the table styles at the style of the chosen table.</summary>
    internal void EditStyle()
    {
        if (Rhino.Commands.Command.InCommand())
        {
            message.Text = "Finish the command that is running first.";
            return;
        }
        try
        {
            TableStylesCommand.Next = Chosen?.Settings.Style;
            RhinoApp.RunScript("_TableStyles", false);
        }
        finally
        {
            TableStylesCommand.Next = null;
        }
    }
}
