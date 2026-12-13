using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>Rows of buttons in Curva Lite's windows and panels.</summary>
internal static class ButtonRow
{
    /// <summary>Controls side by side. Null is empty space that takes what is left.</summary>
    public static TableLayout Of(params Control?[] controls)
    {
        IEnumerable<TableCell> cells = controls.Select(c => new TableCell(c, c is null));
        return new TableLayout(new TableRow(controls.Contains(null) ? cells : cells.Append(new TableCell(null, true))))
        {
            Spacing = new Size(6, 0),
        };
    }

    public static Button Button(string text, Action action, string? tip = null)
    {
        Button button = new() { Text = text, ToolTip = tip };
        button.Click += (_, _) => action();
        return button;
    }
}
