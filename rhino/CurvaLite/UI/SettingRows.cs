using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>Rows with a name and a box. On a narrow page each name stands above its box, so that the box keeps a width to type in.</summary>
internal sealed class SettingRows : Panel, IFitting
{
    /// <summary>A page that is narrower than this has no room for names and boxes beside each other.</summary>
    public const int Narrow = 280;

    /// <summary>How wide the names are, so that the boxes of all groups stand below each other.</summary>
    private const int NameWidth = 120;

    private readonly List<(Label Name, Control Box)> rows = [];
    private bool isNarrow;

    public SettingRows() => Build();

    /// <summary>Add a row.</summary>
    /// <returns>The label with its name.</returns>
    public Label Add(string name, Control box)
    {
        Label label = new() { Text = name, VerticalAlignment = VerticalAlignment.Center };
        rows.Add((label, box));
        Build();
        return label;
    }

    /// <summary>Take all rows away.</summary>
    public void Clear()
    {
        rows.Clear();
        Build();
    }

    /// <inheritdoc/>
    public void Fit(int width)
    {
        if (width < Narrow != isNarrow)
        {
            isNarrow = width < Narrow;
            Build();
        }
    }

    private void Build()
    {
        TableLayout table = new() { Padding = new Padding(8, 4, 0, 4), Spacing = new Size(8, 4) };
        foreach ((Label name, Control box) in rows)
        {
            name.Width = isNarrow ? -1 : NameWidth;
            // A check mark needs no row of its own.
            if (isNarrow && box is not CheckBox)
            {
                table.Rows.Add(name);
                table.Rows.Add(box);
            }
            else if (isNarrow)
            {
                table.Rows.Add(new TableLayout(new TableRow(new TableCell(name, true), box)));
            }
            else
            {
                table.Rows.Add(new TableRow(new TableCell(name), new TableCell(box, true)));
            }
        }
        Content = table;
    }
}
