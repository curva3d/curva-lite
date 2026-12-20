using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>The window in which one field is made or changed. It answers the field, or null when the user cancels.</summary>
internal sealed class FieldDialog : Dialog<FieldDefinition?>
{
    private static readonly string[] Categories = ["General", "Display", "Geometry", "Location"];

    private readonly IFieldSource source;
    private readonly TextBox name = new();
    private readonly ComboBox category = new() { DataStore = Categories };
    private readonly DropDown kind = new();
    private readonly TextBox description = new();
    private readonly CheckBoxList objects = new();
    private readonly CheckBoxList layers = new();

    /// <param name="source">Where the field will be kept.</param>
    /// <param name="field">The field to change, or null for a new one.</param>
    /// <param name="withLimits">Whether the field can be limited to kinds of objects and layers.</param>
    public FieldDialog(IFieldSource source, FieldDefinition? field, bool withLimits = true)
    {
        this.source = source;
        Title = field is null ? "New field" : "Field";
        Padding = new Padding(12);
        kind.DataStore = source.Kinds.Select(k => k.Label).ToList();
        objects.DataStore = source.ObjectKinds;
        layers.DataStore = source.Layers;
        name.Text = field?.Name ?? "";
        category.Text = field?.Category ?? Categories[0];
        kind.SelectedIndex = Math.Max(0, source.Kinds.ToList().FindIndex(k => k.Kind == (field?.Kind ?? "text")));
        description.Text = field?.Description ?? "";
        objects.SelectedKeys = field?.Objects ?? [];
        layers.SelectedKeys = field?.Layers ?? [];
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(Chosen());
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(null);
        DefaultButton = ok;
        TableLayout form = new() { Spacing = new Size(6, 6) };
        form.Rows.Add(new TableRow(new Label { Text = "Name" }, name));
        form.Rows.Add(new TableRow(new Label { Text = "Category" }, category));
        form.Rows.Add(new TableRow(new Label { Text = "Type" }, kind));
        form.Rows.Add(new TableRow(new Label { Text = "Description" }, description));
        if (withLimits)
        {
            form.Rows.Add(new TableRow(new Label { Text = "Objects (none ticked: all)" }, new Scrollable { Content = objects, Size = new Size(260, 120) }));
            form.Rows.Add(new TableRow(new Label { Text = "Layers (none ticked: all)" }, new Scrollable { Content = layers, Size = new Size(260, 100) }));
        }
        Content = new TableLayout(new TableRow(form), new TableRow(ButtonRow.Of(null, ok, AbortButton))) { Spacing = new Size(6, 8) };
    }

    /// <summary>What the user filled in.</summary>
    private FieldDefinition Chosen() => new(
        name.Text.Trim(), string.IsNullOrWhiteSpace(category.Text) ? Categories[0] : category.Text.Trim(),
        source.Kinds[Math.Max(0, kind.SelectedIndex)].Kind, description.Text ?? "",
        [.. objects.SelectedKeys], [.. layers.SelectedKeys]);
}
