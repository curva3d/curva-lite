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

    /// <summary>Buttons side by side, that go on in a next row on a narrow page.</summary>
    public static ButtonFlow Flow(params Control[] controls) => new(controls);

    public static Button Button(string text, Action action, string? tip = null)
    {
        Button button = new() { Text = text, ToolTip = tip };
        button.Click += (_, _) => action();
        return button;
    }
}

/// <summary>Controls side by side, in as many rows as the width of their page needs.</summary>
internal sealed class ButtonFlow : Panel, IFitting
{
    private const int Space = 6;

    /// <summary>The space at both sides of a page.</summary>
    private const int Border = 16;

    private readonly Control[] controls;
    private int[] counts;

    public ButtonFlow(params Control[] controls)
    {
        this.controls = controls;
        counts = [controls.Length];
        Build();
    }

    /// <inheritdoc/>
    public void Fit(int width)
    {
        List<int> rows = [0];
        float used = 0;
        foreach (Control control in controls)
        {
            float wide = control.GetPreferredSize(SizeF.PositiveInfinity).Width + Space;
            if (rows[^1] > 0 && used + wide - Space > width - Border)
            {
                rows.Add(0);
                used = 0;
            }
            rows[^1]++;
            used += wide;
        }
        if (!rows.SequenceEqual(counts))
        {
            counts = [.. rows];
            Build();
        }
    }

    private void Build()
    {
        TableLayout all = new() { Spacing = new Size(0, Space) };
        int next = 0;
        foreach (int count in counts)
        {
            all.Rows.Add(ButtonRow.Of(controls[next..(next + count)]));
            next += count;
        }
        Content = all;
    }
}
