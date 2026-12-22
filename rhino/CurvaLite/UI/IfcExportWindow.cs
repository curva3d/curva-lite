using CurvaLite.Commands;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The window with the options of an IFC file: the version (only IFC 4.3, which is what OPO writes), the level that the file
/// holds, the name of the project, and the tick to stop this window from opening. It answers the choices, or null when the
/// user cancels.
/// </summary>
internal sealed class IfcExportWindow : Dialog<IfcChoices?>
{
    public IfcExportWindow(RhinoDoc doc, IfcChoices now)
    {
        Title = "IFC export options";
        Padding = new Padding(12);
        Resizable = false;
        Level[] levels = [.. LevelStore.Of(doc).List.Buildings.SelectMany(b => b.Levels)];
        DropDown version = new() { Items = { "IFC 4.3" }, SelectedIndex = 0, Enabled = false };
        DropDown level = new();
        level.Items.Add(new ListItem { Text = "All levels", Key = "" });
        level.Items.AddRange(levels.Select(l => new ListItem { Text = l.Name, Key = l.Id.ToString() }));
        level.SelectedIndex = Array.FindIndex(levels, l => l.Id == now.Level) + 1;
        TextBox project = new() { Text = now.Project, PlaceholderText = "The name of the file" };
        CheckBox always = new() { Text = "Always use these settings", Checked = now.Always };
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(new IfcChoices(
            project.Text.Trim(), level.SelectedIndex <= 0 ? null : Guid.Parse(level.SelectedKey), always.Checked == true));
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(null);
        DefaultButton = ok;
        Content = new TableLayout(
            new TableRow(new Label { Text = "Version" }, version),
            new TableRow(new Label { Text = "Level" }, level),
            new TableRow(new Label { Text = "Project name" }, project),
            new TableRow(null, always),
            ButtonRow.Of(null, ok, AbortButton))
        { Spacing = new Size(6, 8) };
    }
}
