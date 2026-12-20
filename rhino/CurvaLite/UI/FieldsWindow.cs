using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>The window with the fields of the file: make, change and remove them, give them starting values, and filter them.</summary>
internal sealed class FieldsWindow : Dialog
{
    /// <param name="model">The document.</param>
    public FieldsWindow(DocumentModel model)
    {
        Title = "Fields of the file";
        Padding = new Padding(12);
        Resizable = true;
        Editor = new FieldEditor(new DocumentFieldSource(model));
        Button close = new() { Text = "Close" };
        close.Click += (_, _) => Close();
        DefaultButton = AbortButton = close;
        Content = new TableLayout(
            new TableRow(new Label { Text = "Every object that a field is meant for has it. Type a starting value in the Value column." }),
            new TableRow(Editor) { ScaleHeight = true },
            new TableRow(ButtonRow.Of(null, close)))
        { Spacing = new Size(6, 8) };
    }

    /// <summary>The list, for tests.</summary>
    internal FieldEditor Editor { get; }
}
