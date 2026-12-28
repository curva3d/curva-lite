using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>
/// A cell of a list with a drop-down of names. Eto's own cell shows a second drop-down while it is not open for editing: that
/// one takes the arrow keys and shows another name, but the row never hears of it. Here there is one, and each choice is kept
/// at once.
/// </summary>
internal static class ListCell
{
    /// <summary>A cell for rows of this type.</summary>
    /// <param name="names">The names to choose from, asked again for each row and each time the cell is entered.</param>
    /// <param name="get">The name that a row has.</param>
    /// <param name="set">Gives a row the name that was chosen.</param>
    public static CustomCell Of<TRow>(Func<IEnumerable<string>> names, Func<TRow, string> get, Action<TRow, string> set)
        where TRow : class => new()
    {
        CreateCell = _ =>
        {
            DropDown list = new();
            list.SelectedIndexChanged += (_, _) =>
            {
                if (list.Tag is TRow row && list.SelectedKey is { } chosen && chosen != get(row))
                {
                    set(row, chosen);
                    // A row may refuse the name. When the choice made the list new, the cell shows another row by now.
                    if (ReferenceEquals(list.Tag, row))
                    {
                        Show(list, row, names, get);
                    }
                }
            };
            list.GotFocus += (_, _) =>
            {
                if (list.Tag is TRow row)
                {
                    Show(list, row, names, get);
                }
            };
            return list;
        },
        ConfigureCell = (e, control) => Show((DropDown)control, e.Item as TRow, names, get),
    };

    /// <summary>Show the name of a row. The grid uses a control again for other rows, so nothing is told while it changes.</summary>
    private static void Show<TRow>(DropDown list, TRow? row, Func<IEnumerable<string>> names, Func<TRow, string> get)
        where TRow : class
    {
        list.Tag = null;
        string[] now = row is null ? [] : [.. names()];
        if (!list.Items.Select(i => i.Key).SequenceEqual(now))
        {
            list.Items.Clear();
            list.Items.AddRange(now.Select(n => new ListItem { Key = n, Text = n }));
        }
        list.SelectedIndex = row is null ? -1 : Array.IndexOf(now, get(row));
        list.Tag = row;
    }
}
