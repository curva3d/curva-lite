using System.Collections.ObjectModel;
using CurvaLite.Dwg;
using Eto.Drawing;
using Eto.Forms;
using Rhino.Display;


namespace CurvaLite.UI;

/// <summary>The window of the DWG export: the layouts to tick, the folder, and the DWG version.</summary>
internal sealed class DwgExportDialog : Dialog<DwgChoice?>
{
    private readonly ObservableCollection<LayoutRow> rows = [];
    private readonly TextBox folder = new() { PlaceholderText = "Folder for the DWG files" };
    private readonly DropDown version = new()
    {
        DataStore = DwgNames.Versions.Select(v => v.Name).ToArray(),
    };
    private readonly CheckBox lightweight = new() { Text = "Light polylines" };
    private readonly CheckBox fullPath = new() { Text = "Write a layer in a layer as Parent$Child" };
    private readonly CheckBox trueColour = new() { Text = "True colours (RGB)" };

    private DwgExportDialog(RhinoPageView[] layouts)
    {
        Title = "Export to DWG";
        Padding = new Padding(12);
        Resizable = true;
        foreach (RhinoPageView layout in layouts)
        {
            rows.Add(new LayoutRow(layout));
        }
        folder.Text = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        DwgSettings last = DwgSettings.Last;
        version.SelectedIndex = Math.Max(0, Array.FindIndex(DwgNames.Versions, v => v.Version == last.Version));
        lightweight.Checked = last.LightweightPolylines;
        fullPath.Checked = last.FullLayerPath;
        trueColour.Checked = last.TrueColour;
        GridView grid = new() { DataStore = rows, Size = new Size(360, 180), AllowMultipleSelection = false };
        grid.Columns.Add(new GridColumn
        {
            HeaderText = "Export", Editable = true, Width = 70, Sortable = false,
            DataCell = new CheckBoxCell { Binding = Binding.Property((LayoutRow r) => r.Ticked) },
        });
        grid.Columns.Add(new GridColumn
        {
            HeaderText = "Layout", Editable = false, Sortable = false,
            DataCell = new TextBoxCell { Binding = Binding.Property((LayoutRow r) => r.Name) },
        });
        Button browse = new() { Text = "Browse…" };
        browse.Click += (_, _) => Browse();
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Accept();
        Button cancel = new() { Text = "Cancel" };
        cancel.Click += (_, _) => Close(null);
        DefaultButton = ok;
        AbortButton = cancel;
        Content = new StackLayout
        {
            Spacing = 8,
            Items =
            {
                new Label { Text = "Layouts to export:" },
                new StackLayoutItem(grid, true),
                new Label { Text = "Folder:" },
                new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, Items = { new StackLayoutItem(folder, true), browse } },
                new Label { Text = "DWG version:" },
                version,
                lightweight,
                fullPath,
                trueColour,
                new Label { Text = "Each layout becomes one file, named after it. Lines are flat and at true size." },
                new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalContentAlignment = HorizontalAlignment.Right, Items = { cancel, ok } },
            },
        };
    }

    /// <summary>Shows the window. Null when it is cancelled, or when no layout is ticked.</summary>
    internal static DwgChoice? Ask(RhinoPageView[] layouts)
    {
        DwgExportDialog dialog = new(layouts);
        return dialog.ShowModal();
    }

    private void Browse()
    {
        SelectFolderDialog pick = new() { Directory = folder.Text };
        if (pick.ShowDialog((Control?)null) == DialogResult.Ok)
        {
            folder.Text = pick.Directory;
        }
    }

    private void Accept()
    {
        List<RhinoPageView> chosen = [.. rows.Where(r => r.Ticked == true).Select(r => r.Page)];
        if (chosen.Count == 0)
        {
            MessageBox.Show(this, "Tick at least one layout.", MessageBoxType.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(folder.Text))
        {
            MessageBox.Show(this, "Choose a folder.", MessageBoxType.Warning);
            return;
        }
        int index = Math.Max(0, version.SelectedIndex);
        DwgSettings settings = new(DwgNames.Versions[index].Version, lightweight.Checked == true, fullPath.Checked == true, trueColour.Checked == true);
        Close(new DwgChoice(chosen, folder.Text.Trim(), settings));
    }

    /// <summary>A layout with its tick.</summary>
    private sealed class LayoutRow(RhinoPageView page)
    {
        public RhinoPageView Page { get; } = page;

        public string Name { get; } = page.PageName ?? "Layout";

        public bool? Ticked { get; set; } = true;
    }
}
