using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>A part of a style in the list of its parts.</summary>
/// <param name="Title">What the user sees.</param>
/// <param name="Rows">The keys of the values that belong to it.</param>
/// <param name="Toggle">The key of the switch that says whether the style has it, or null for a part that every style has.</param>
/// <param name="Without">The key of a switch: the part is listed only while that switch is off, or null for a part that is always listed.</param>
internal sealed record StylePartEntry(string Title, string[] Rows, string? Toggle = null, string? Without = null);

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
    private readonly Button up = new() { Text = "Up" };
    private readonly Button down = new() { Text = "Down" };
    private StylePartEntry[] parts;
    private readonly Func<string, bool> has;
    private readonly Action<bool> press;
    private readonly Action<int, bool>? move;
    private readonly Action<int>? remove;
    private readonly ContextMenu? addPopup;
    private readonly (string Title, Action Add)[] addChoices;
    private bool isFilling;

    /// <param name="parts">The parts, in their order. The first one is chosen at the start.</param>
    /// <param name="has">Whether the style has the part with this switch.</param>
    /// <param name="set">Switch a part on or off.</param>
    /// <param name="chosen">The user chose another part.</param>
    /// <param name="move">Move the part with this number up (true) or down (false). Null for a list whose order is fixed,
    /// which then has no arrows.</param>
    /// <param name="remove">Take the part with this number out of the list, for a list whose parts change. Its button then
    /// says Remove, and it is the part of the list that is left out, not a switch.</param>
    /// <param name="addMenu">The kinds of part that can be added, each with what it does. Its button then opens them, for a list
    /// whose parts change. Null for a style that adds parts by their switches.</param>
    public StylePartList(
        StylePartEntry[] parts, Func<string, bool> has, Action<string, bool> set, Action chosen, Action<int, bool>? move = null,
        Action<int>? remove = null, (string Title, Action Add)[]? addMenu = null)
    {
        (this.parts, this.has, this.move, this.remove) = (parts, has, move, remove);
        up.Click += (_, _) => this.move?.Invoke(list.SelectedIndex, true);
        down.Click += (_, _) => this.move?.Invoke(list.SelectedIndex, false);
        void Set(bool isOn)
        {
            if (Chosen.Toggle is { } key && has(key) != isOn)
            {
                set(key, isOn);
            }
        }
        addChoices = addMenu ?? [];
        if (addMenu is not null)
        {
            addPopup = new ContextMenu([.. addMenu.Select(a => new ButtonMenuItem { Text = a.Title })]);
            for (int i = 0; i < addMenu.Length; i++)
            {
                Action run = addMenu[i].Add;
                ((ButtonMenuItem)addPopup.Items[i]).Click += (_, _) => run();
            }
        }
        if (remove is not null)
        {
            leaveOut.Text = menuLeaveOut.Text = "Remove";
        }
        press = Set;
        add.Click += (_, _) => { if (addPopup is not null) { addPopup.Show(add); } else { Set(true); } };
        leaveOut.Click += (_, _) => { if (this.remove is { } take) { take(list.SelectedIndex); } else { Set(false); } };
        menuAdd.Click += (_, _) => { if (addPopup is not null) { addPopup.Show(list); } else { Set(true); } };
        menuLeaveOut.Click += (_, _) => { if (this.remove is { } take) { take(list.SelectedIndex); } else { Set(false); } };
        list.ContextMenu = new ContextMenu(menuAdd, menuLeaveOut);
        list.SelectedIndexChanged += (_, _) =>
        {
            if (!isFilling)
            {
                // The buttons follow the chosen part at once, whether or not the window shows the part again.
                Fill();
                chosen();
            }
        };
        Spacing = new Size(0, 4);
        Rows.Add(new TableRow(list) { ScaleHeight = true });
        Rows.Add(new TableRow(ButtonRow.Of(add, leaveOut)));
        if (move is not null)
        {
            Rows.Add(new TableRow(ButtonRow.Of(up, down)));
        }
        Rows.Add(new TableRow(note));
        Fill();
    }

    /// <summary>The part that is chosen.</summary>
    public StylePartEntry Chosen => ListedParts[Math.Min(Math.Max(0, list.SelectedIndex), ListedParts.Length - 1)];

    /// <summary>The parts that the style has now, in their order: those with a switch that is off, and those without one.</summary>
    private StylePartEntry[] ListedParts => [.. parts.Where(p => p.Without is not { } key || !has(key))];

    /// <summary>The number of the part that is chosen, among the parts of the list.</summary>
    public int Index => Math.Max(0, list.SelectedIndex);

    /// <summary>Whether the values with this key are to be seen: those of the chosen part, when the style has it.</summary>
    public bool Shows(string key) => Chosen.Rows.Contains(key) && (Chosen.Toggle is not { } toggle || has(toggle));

    /// <summary>The entries as the list shows them, for tests.</summary>
    internal IEnumerable<string> Listed => list.Items.Select(i => i.Text);

    /// <summary>The keys of all values and switches in the list, for tests.</summary>
    internal IEnumerable<string> Keys => parts.SelectMany(p => p.Toggle is { } toggle ? [toggle, .. p.Rows] : p.Rows);

    /// <summary>Choose a part by its title.</summary>
    internal void Choose(string title) => list.SelectedIndex = Array.FindIndex(ListedParts, p => p.Title == title);

    /// <summary>Press the button Add or Leave out, for tests.</summary>
    internal void Press(bool isAdd) => press(isAdd);

    /// <summary>Whether the buttons Add and Leave out can be pressed, for tests.</summary>
    internal (bool Add, bool LeaveOut) Can => (add.Enabled, leaveOut.Enabled);

    /// <summary>Whether the arrows Up and Down can be pressed, for tests.</summary>
    internal (bool Up, bool Down) Moves => (up.Enabled, down.Enabled);

    /// <summary>Choose a kind from the Add menu by its title, for tests.</summary>
    internal void AddFromMenu(string title) => addChoices.First(a => a.Title == title).Add();

    /// <summary>Press Remove for the chosen part, for tests.</summary>
    internal void RemoveChosen() => remove?.Invoke(list.SelectedIndex);

    /// <summary>Press the arrow Up (true) or Down (false) for the chosen part, for tests.</summary>
    internal void MoveChosen(bool isUp) => move?.Invoke(list.SelectedIndex, isUp);

    /// <summary>Replace the parts shown, for a list whose parts change, as a railing's do. The chosen part stays chosen where it still is.</summary>
    internal void SetParts(StylePartEntry[] next)
    {
        parts = next;
        Fill();
    }

    /// <summary>Show what the style has now.</summary>
    public void Fill()
    {
        isFilling = true;
        StylePartEntry[] shown = ListedParts;
        int chosen = Math.Min(Math.Max(0, list.SelectedIndex), shown.Length - 1);
        string[] titles = [.. shown.Select(p => p.Toggle is { } key && !has(key) ? $"{p.Title} (left out)" : p.Title)];
        if (!titles.SequenceEqual(Listed))
        {
            list.Items.Clear();
            list.Items.AddRange(titles.Select(t => new ListItem { Text = t }));
        }
        list.SelectedIndex = chosen;
        string? toggle = shown[chosen].Toggle;
        bool isOn = toggle is null || has(toggle);
        if (addPopup is not null || remove is not null)
        {
            // A list whose parts change: a part is added from the menu, and one that is left is removed, but the last stays.
            add.Enabled = menuAdd.Enabled = addPopup is not null;
            leaveOut.Enabled = menuLeaveOut.Enabled = remove is not null && parts.Length > 1;
        }
        else
        {
            add.Enabled = menuAdd.Enabled = !isOn;
            leaveOut.Enabled = menuLeaveOut.Enabled = toggle is not null && isOn;
        }
        up.Enabled = move is not null && chosen > 0;
        down.Enabled = move is not null && chosen < shown.Length - 1;
        note.Text = !isOn ? "Left out of this style." : shown[chosen].Rows.Length == 0 ? "It has no values of its own." : "";
        isFilling = false;
    }
}
