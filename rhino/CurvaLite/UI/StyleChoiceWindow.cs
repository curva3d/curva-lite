using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The small window that comes first when a section line or a drawing is made: the style to start from. Its answer is the
/// name of the style, or null when the user cancels.
/// </summary>
internal sealed class StyleChoiceWindow : Dialog<bool>
{
    private readonly DropDown list = new();

    public StyleChoiceWindow(string title, string[] names, string chosen)
    {
        Title = title;
        Padding = new Padding(12);
        list.Items.AddRange(names.Select(n => new ListItem { Text = n }));
        list.SelectedIndex = Math.Max(0, Array.IndexOf(names, chosen));
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(true);
        DefaultButton = ok;
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(false);
        Content = new TableLayout(new TableRow(new Label { Text = "Style" }, new TableCell(list, true)), ButtonRow.Of(null, ok, AbortButton))
        { Spacing = new Size(6, 8) };
    }

    /// <summary>The style that is chosen.</summary>
    internal string Chosen
    {
        get => list.SelectedKey ?? list.Items[list.SelectedIndex].Text;
        set => list.SelectedIndex = Math.Max(0, list.Items.ToList().FindIndex(i => i.Text == value));
    }

    /// <summary>Ask for a style. Null when the user cancels. In a script, or with one style only, the chosen one without a window.</summary>
    public static string? Ask(RhinoDoc doc, StylesOf of, string chosen, bool isInteractive)
    {
        string[] names = StyleLists.Names(doc, of);
        if (!isInteractive || names.Length < 2)
        {
            // With one style there is nothing to choose.
            return chosen;
        }
        using StyleChoiceWindow window = new($"{of.Words()} style", names, chosen);
        window.UseRhinoStyle();
        return window.ShowSemiModal(doc, RhinoEtoApp.MainWindowForDocument(doc)) ? window.Chosen : null;
    }
}
