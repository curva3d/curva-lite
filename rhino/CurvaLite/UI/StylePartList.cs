using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>A part of a style in the list of its parts.</summary>
/// <param name="Title">What the user sees.</param>
/// <param name="Rows">The keys of the values that belong to it.</param>
/// <param name="Toggle">The key of the switch that says whether the style has it, or null for a part that every style has.</param>
internal sealed record StylePartEntry(string Title, string[] Rows, string? Toggle = null);

/// <summary>
/// The parts of a style as a list, with buttons and a right-click menu to add one or leave it out. The parts have a fixed
/// order, so there are no arrows. The window shows the values of the chosen part beside the list. Every kind of style whose
/// parts can be left out can use it.
/// </summary>
internal sealed class StylePartList : TableLayout
{
    private readonly ListBox list = new() { Size = new Size(140, 200) };
    private readonly Label note = new() { Wrap = WrapMode.Word, Width = 140, Height = 40 };
    private readonly Button add = new() { Text = "Add" };
    private readonly Button leaveOut = new() { Text = "Leave out" };
    private readonly ButtonMenuItem menuAdd = new() { Text = "Add" };
    private readonly ButtonMenuItem menuLeaveOut = new() { Text = "Leave out" };
    private readonly StylePartEntry[] parts;
    private readonly Func<string, bool> has;
    private readonly Action<bool> press;
    private bool isFilling;

    /// <param name="parts">The parts, in their order. The first one is chosen at the start.</param>
    /// <param name="has">Whether the style has the part with this switch.</param>
    /// <param name="set">Switch a part on or off.</param>
    /// <param name="chosen">The user chose another part.</param>
    public StylePartList(StylePartEntry[] parts, Func<string, bool> has, Action<string, bool> set, Action chosen)
    {
        (this.parts, this.has) = (parts, has);
        void Set(bool isOn)
        {
            if (Chosen.Toggle is { } key && has(key) != isOn)
            {
                set(key, isOn);
            }
        }
        press = Set;
        add.Click += (_, _) => Set(true);
        leaveOut.Click += (_, _) => Set(false);
        menuAdd.Click += (_, _) => Set(true);
        menuLeaveOut.Click += (_, _) => Set(false);
        list.ContextMenu = new ContextMenu(menuAdd, menuLeaveOut);
        list.SelectedIndexChanged += (_, _) =>
        {
            if (!isFilling)
            {
                chosen();
            }
        };
        Spacing = new Size(0, 4);
        Rows.Add(new TableRow(list) { ScaleHeight = true });
        Rows.Add(new TableRow(ButtonRow.Of(add, leaveOut)));
        Rows.Add(new TableRow(note));
        Fill();
    }

    /// <summary>The part that is chosen.</summary>
    public StylePartEntry Chosen => parts[Math.Max(0, list.SelectedIndex)];

    /// <summary>Whether the values with this key are to be seen: those of the chosen part, when the style has it.</summary>
    public bool Shows(string key) => Chosen.Rows.Contains(key) && (Chosen.Toggle is not { } toggle || has(toggle));

    /// <summary>The entries as the list shows them, for tests.</summary>
    internal IEnumerable<string> Listed => list.Items.Select(i => i.Text);

    /// <summary>The keys of all values and switches in the list, for tests.</summary>
    internal IEnumerable<string> Keys => parts.SelectMany(p => p.Toggle is { } toggle ? [toggle, .. p.Rows] : p.Rows);

    /// <summary>Choose a part by its title.</summary>
    internal void Choose(string title) => list.SelectedIndex = Array.FindIndex(parts, p => p.Title == title);

    /// <summary>Press the button Add or Leave out, for tests.</summary>
    internal void Press(bool isAdd) => press(isAdd);

    /// <summary>Whether the buttons Add and Leave out can be pressed, for tests.</summary>
    internal (bool Add, bool LeaveOut) Can => (add.Enabled, leaveOut.Enabled);

    /// <summary>Show what the style has now.</summary>
    public void Fill()
    {
        isFilling = true;
        int chosen = Math.Max(0, list.SelectedIndex);
        string[] titles = [.. parts.Select(p => p.Toggle is { } key && !has(key) ? $"{p.Title} (left out)" : p.Title)];
        if (!titles.SequenceEqual(Listed))
        {
            list.Items.Clear();
            list.Items.AddRange(titles.Select(t => new ListItem { Text = t }));
        }
        list.SelectedIndex = chosen;
        string? toggle = parts[chosen].Toggle;
        bool isOn = toggle is null || has(toggle);
        add.Enabled = menuAdd.Enabled = !isOn;
        leaveOut.Enabled = menuLeaveOut.Enabled = toggle is not null && isOn;
        note.Text = !isOn ? "Left out of this style." : parts[chosen].Rows.Length == 0 ? "It has no values of its own." : "";
        isFilling = false;
    }
}
