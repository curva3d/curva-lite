using System.Globalization;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>Values of something that the user changes one by one: sizes, numbers, switches and choices, each with its name.</summary>
/// <typeparam name="T">What has the values. It never changes; a change makes another one.</typeparam>
/// <param name="doc">The document, for its unit.</param>
/// <param name="current">What is shown, or null for nothing.</param>
/// <param name="change">Take over what the user made of it.</param>
internal sealed class ValueRows<T>(RhinoDoc doc, Func<T?> current, Action<T, T> change)
    where T : class
{
    private sealed record Row(string Key, Label Label, Control Control, Action<T?> Show, Func<string> Text, Action<string> Enter)
    {
        /// <summary>Whether the value does something for what is shown.</summary>
        public bool Applies { get; set; } = true;
    }

    /// <summary>Which of the values are to be seen now, when not all of them are.</summary>
    private Func<string, bool>? within;

    private readonly List<Row> rows = [];

    /// <summary>The values that do something for what is shown, with their names, whether or not they are in view.</summary>
    public IEnumerable<(string Label, string Value)> Values =>
        rows.Where(r => r.Applies).Select(r => (r.Label.Text, r.Text()));

    /// <summary>Type a value, or choose one by its key.</summary>
    public void Type(string key, string text) => rows.First(r => r.Key == key).Enter(text);

    /// <summary>Show the values of something.</summary>
    public void Show(T? shown) => rows.ForEach(r => r.Show(shown));

    /// <summary>The rows so far as a table.</summary>
    public TableLayout Table()
    {
        TableLayout table = new() { Spacing = new Size(8, 4) };
        foreach (Row row in rows)
        {
            table.Rows.Add(new TableRow(new TableCell(row.Label), new TableCell(row.Control, true)));
        }
        return table;
    }

    /// <summary>Show every row again, so that what was hidden for one style shows for another.</summary>
    public void ShowAll()
    {
        rows.ForEach(r => r.Applies = true);
        View();
    }

    /// <summary>Hide every row but these.</summary>
    public void HideAllBut(params string[] keys)
    {
        rows.Where(r => !keys.Contains(r.Key)).ToList().ForEach(r => r.Applies = false);
        View();
    }

    /// <summary>Change the name of a value, or hide it where it does nothing.</summary>
    public void Show(string key, string label, bool isVisible)
    {
        Row row = rows.First(r => r.Key == key);
        row.Label.Text = label;
        row.Applies = isVisible;
        View();
    }

    /// <summary>Keep in view only the values that <paramref name="keys"/> answers yes for.</summary>
    public void Within(Func<string, bool>? keys)
    {
        within = keys;
        View();
    }

    private void View() => rows.ForEach(r => r.Label.Visible = r.Control.Visible = r.Applies && (within?.Invoke(r.Key) ?? true));

    /// <summary>The keys of all rows, for tests.</summary>
    internal IEnumerable<string> RowKeys => rows.Select(r => r.Key);

    /// <summary>The text of a value.</summary>
    public string Text(string key) => rows.First(r => r.Key == key).Text();

    /// <summary>Whether a row is there to see, for tests.</summary>
    public bool IsShown(string key) => rows.First(r => r.Key == key).Control.Visible;

    public void AddLength(string key, string label, Func<T, double> read, Func<T, double, T> write) =>
        // What cannot be read becomes nothing, which the core refuses with the reason.
        AddText(key, label, s => SettingField.ShowExactly(read(s), doc),
            (s, text) => write(s, SettingField.ReadLength(text, doc, out double metres) ? metres : 0));

    /// <summary>A number without a unit. What cannot be read changes nothing.</summary>
    public void AddNumber(string key, string label, Func<T, double> read, Func<T, double, T> write) =>
        AddText(key, label, s => read(s).ToString("0.######", CultureInfo.CurrentCulture),
            (s, text) => double.TryParse(text.Trim().TrimEnd('°'), NumberStyles.Float, CultureInfo.CurrentCulture, out double number) ? write(s, number) : s);

    public void AddColour(string key, string label, Func<T, string?> read, Func<T, string, T> write)
    {
        ColorPicker picker = new() { AllowAlpha = false };
        static string Text(Color c) => $"#{c.Rb:x2}{c.Gb:x2}{c.Bb:x2}";
        picker.ValueChanged += (_, _) => Change(s => read(s) is { } now && now != Text(picker.Value) ? write(s, Text(picker.Value)) : s);
        Add(new Row(key, new Label { Text = label }, picker,
            s => picker.Value = s is not null && read(s) is { } text && Color.TryParse(text, out Color colour) ? colour : Colors.Black,
            () => Text(picker.Value), text => picker.Value = Color.Parse(text)));
    }

    /// <summary>A row with a control of its own. <paramref name="show"/> puts a style in it.</summary>
    public void AddControl(string key, string label, Control control, Action<T?> show) =>
        Add(new Row(key, new Label { Text = label }, control, show, () => "", _ => { }));

    public void AddCount(string key, string label, Func<T, int> read, Func<T, int, T> write) =>
        AddText(key, label, s => $"{read(s)}", (s, text) => int.TryParse(text.Trim(), out int count) && count >= 0 ? write(s, count) : s);

    public void AddToggle(string key, string label, Func<T, bool> read, Func<T, bool, T> write)
    {
        CheckBox box = new();
        box.CheckedChanged += (_, _) => Change(s => read(s) == (box.Checked == true) ? s : write(s, box.Checked == true));
        Add(new Row(key, new Label { Text = label }, box, s => box.Checked = s is not null && read(s),
            () => box.Checked == true ? "Yes" : "No", text => box.Checked = text == "Yes"));
    }

    public DropDown AddChoice(string key, string label, IEnumerable<ProfileChoice> choices, Func<T, string?> read, Func<T, string, T> write)
    {
        DropDown list = new();
        list.Items.AddRange(choices.Select(c => new ListItem { Text = c.Label, Key = c.Key }));
        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0)
            {
                Change(s => read(s) == list.SelectedKey ? s : write(s, list.SelectedKey));
            }
        };
        Add(new Row(key, new Label { Text = label }, list, s => list.SelectedKey = s is null ? null : read(s),
            () => list.SelectedValue is ListItem item ? item.Text : "", text => list.SelectedKey = text));
        return list;
    }

    /// <param name="key">What it is called in the window.</param>
    /// <param name="label">What the user sees.</param>
    /// <param name="show">The text for a style.</param>
    /// <param name="write">The style with another text.</param>
    /// <param name="codes">What can be put in the text from a list, because nobody knows those codes by heart.</param>
    /// <param name="add">The text with such a code.</param>
    public void AddText(
        string key, string label, Func<T, string> show, Func<T, string, T> write,
        (string Name, string Code)[]? codes = null, Func<string, string, string>? add = null, bool lines = false)
    {
        // A label of several lines is typed as lines in a large box; the style keeps a sign for each new line.
        TextControl box = lines ? new TextArea { Width = 240, Height = 80 } : new TextBox { Width = 240 };
        string Typed() => lines ? box.Text.Replace("\r\n", "\n").Replace("\n", "\\n") : box.Text;
        string Shown(string saved) => lines ? saved.Replace("\\n", "\n") : saved;
        void Commit() => Change(s => Typed() == show(s) ? s : write(s, Typed()));
        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Enter && !lines)
            {
                Commit();
                e.Handled = true;
            }
        };
        Control shown = codes is null || add is null ? box : new TableLayout(box, CodeList("Add a value...", codes, code =>
        {
            box.Text = add(box.Text, code);
            Commit();
        })) { Spacing = new Size(0, 2) };
        Add(new Row(key, new Label { Text = label }, shown, s => box.Text = s is null ? "" : Shown(show(s)), Typed, text =>
        {
            box.Text = Shown(text);
            Commit();
        }));
    }

    /// <summary>A list that does something with the code that the user chooses, and is ready for the next one.</summary>
    public static DropDown CodeList(string title, (string Name, string Code)[] codes, Action<string> choose)
    {
        DropDown list = new();
        list.Items.Add(title, "");
        foreach ((string name, string code) in codes)
        {
            list.Items.Add(name, code);
        }
        list.SelectedIndex = 0;
        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedIndex > 0)
            {
                string code = list.SelectedKey;
                list.SelectedIndex = 0;
                choose(code);
            }
        };
        return list;
    }

    private void Add(Row row)
    {
        (row.Label.VerticalAlignment, row.Label.Width) = (VerticalAlignment.Center, 130);
        rows.Add(row);
    }

    private void Change(Func<T, T> make)
    {
        if (current() is { } old)
        {
            change(old, make(old));
        }
    }
}
