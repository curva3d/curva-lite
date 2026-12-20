using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Drawings;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The page of Rhino's Properties panel for a table that is placed in the model or on a layout: its name, its style and
/// whether it is dynamic. It is the same table as in the Tables panel, so a change shows there too, and the drawing shows the
/// new contents at once. Changes in the model still wait for <c>UpdateTables</c>.
/// </summary>
internal sealed class TablePage : ObjectPropertiesPage
{
    private readonly TextBox name = new();
    private readonly TextBox description = new() { PlaceholderText = "Description" };
    private readonly DropDown style = new();
    private readonly CheckBox isDynamic = new() { Text = "Dynamic" };
    private readonly FittingPage page;
    private RhinoDoc? doc;
    private Guid block;
    private bool isShowing;

    public TablePage()
    {
        name.LostFocus += (_, _) => Commit();
        description.LostFocus += (_, _) => Change("description", description.Text.Trim(), () => true);
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Enter)
            {
                Commit();
                e.Handled = true;
            }
        };
        style.SelectedIndexChanged += (_, _) => Change("style", style.SelectedKey, () => style.SelectedIndex >= 0);
        isDynamic.CheckedChanged += (_, _) => Change("dynamic", isDynamic.Checked == true, () => isDynamic.Checked is not null);
        // Rhino asks for the control more than once, and a new one each time would leave the one that shows empty.
        page = new FittingPage(new Panel
        {
            Content = new TableLayout(
                new TableRow(new Label { Text = "Name" }),
                new TableRow(name),
                new TableRow(new Label { Text = "Description" }),
                new TableRow(description),
                new TableRow(new Label { Text = "Style" }),
                new TableRow(style),
                new TableRow(isDynamic)) { Spacing = new Size(0, 4) },
            Padding = new Padding(8),
        });
    }

    /// <inheritdoc/>
    public override string EnglishPageTitle => "Table";

    /// <inheritdoc/>
    public override object PageControl => page;

    /// <summary>Type a name and leave the box, for tests.</summary>
    internal void Rename(string text)
    {
        name.Text = text;
        Commit();
    }

    /// <summary>The controls, for tests.</summary>
    internal (TextBox Name, DropDown Style, CheckBox Dynamic) Controls => (name, style, isDynamic);

    /// <summary>Type a description and leave the box, for tests.</summary>
    internal void Describe(string text)
    {
        description.Text = text;
        Change("description", description.Text.Trim(), () => true);
    }

    /// <inheritdoc/>
    public override System.Drawing.Icon PageIcon(System.Drawing.Size sizeInPixels) => Icons.Make(ObjectKind.Table, sizeInPixels);

    /// <inheritdoc/>
    public override bool ShouldDisplay(ObjectPropertiesPageEventArgs e) => One(e) is not null;

    /// <inheritdoc/>
    public override void UpdatePage(ObjectPropertiesPageEventArgs e)
    {
        if (One(e) is { } placed)
        {
            Use(e.Document, placed.Block.Id);
        }
    }

    /// <summary>One table, and nothing else, is selected.</summary>
    private static PlacedTable? One(ObjectPropertiesPageEventArgs e) => e.Objects.Length == 1 ? PlacedTable.Of(e.Objects[0]) : null;

    /// <summary>Show the page for a placed table.</summary>
    internal void Use(RhinoDoc document, Guid placed)
    {
        (doc, block) = (document, placed);
        isShowing = true;
        if (Models.Find(document) is { } model && PlacedTable.Find(document, placed) is { } found && model.Tables.Find(found.Table) is { } table)
        {
            name.Text = table.Settings.Name;
            description.Text = table.Settings.Description;
            string[] styles = [.. model.StylesOf(ObjectKind.Table).Styles.Select(s => s.Name)];
            style.Items.Clear();
            style.Items.AddRange(styles.Select(s => new ListItem { Text = s, Key = s }));
            style.SelectedKey = table.Settings.Style;
            isDynamic.Checked = table.Settings.Dynamic;
        }
        isShowing = false;
    }

    private void Commit() => Change("name", name.Text.Trim(), () => name.Text.Trim().Length > 0);

    private void Change(string key, JsonNode value, Func<bool> isChosen)
    {
        if (isShowing || doc is null || !isChosen() || Models.Find(doc) is not { } model || PlacedTable.Find(doc, block) is not { } placed)
        {
            return;
        }
        Guard.Run(() =>
        {
            Table? table = model.Tables.Find(placed.Table) ?? throw new CoreException("The table was removed in the Tables panel.");
            if (SameValue(table, key, value))
            {
                return;
            }
            List<JsonObject> edits = [TableEdits.Change([table.Id], key, value)];
            if (key == "dynamic" && !value.GetValue<bool>())
            {
                // It keeps what it lists now, and the user adds and takes out from there.
                edits.Add(TableEdits.Change([table.Id], "objects", Edits.Ids(model.Tables.Content(model.Core, table.Id).Rows.SelectMany(r => r.Ids))));
            }
            uint record = doc.BeginUndoRecord("Change table");
            try
            {
                model.Edit([.. edits]);
                TableBlocks.Replace(doc, placed, model.Tables.Content(model.Core, table.Id));
            }
            finally
            {
                doc.EndUndoRecord(record);
            }
        });
        Use(doc, block);
    }

    private static bool SameValue(Table table, string key, JsonNode value) => key switch
    {
        "name" => table.Settings.Name == value.GetValue<string>(),
        "style" => table.Settings.Style == value.GetValue<string>(),
        "description" => table.Settings.Description == value.GetValue<string>(),
        _ => table.Settings.Dynamic == value.GetValue<bool>(),
    };
}
