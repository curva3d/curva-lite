using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>A window with styles that are a list of values: sizes, numbers, switches and choices.</summary>
/// <typeparam name="T">The kind of style.</typeparam>
internal abstract class ValuesWindow<T> : StylesWindow
    where T : class, IStyle
{
    private readonly ValueRows<T> rows;

    protected ValuesWindow(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft) => rows = new ValueRows<T>(doc, () => IsLoading ? null : Chosen, Change);

    /// <summary>The style that is shown.</summary>
    internal T? Chosen => (T?)Current;

    /// <summary>The values that are shown, with their names, for tests.</summary>
    internal IEnumerable<(string Label, string Value)> Values => rows.Values;

    /// <summary>Type a value, or choose one by its key.</summary>
    internal void Type(string key, string text) => rows.Type(key, text);

    /// <summary>Whether a row is there to see, for tests.</summary>
    internal bool IsShown(string key) => rows.IsShown(key);

    /// <summary>The list of the parts, where the window has one.</summary>
    internal StylePartList? PartList { get; private set; }

    /// <summary>The values that no part in the list shows, which nobody could ever reach. For tests.</summary>
    internal IEnumerable<string> Unreachable => PartList is { } list ? rows.RowKeys.Except(list.Keys) : [];

    /// <inheritdoc/>
    protected override void ShowParts() => rows.Show(Chosen);

    /// <inheritdoc/>
    protected override void AfterParts()
    {
        if (PartList is { } list)
        {
            list.Visible = true;
            list.Fill();
            rows.Within(list.Shows);
        }
    }

    /// <summary>Show no list of parts, and all the values that there are.</summary>
    protected void WithoutParts()
    {
        if (PartList is { } list)
        {
            list.Visible = false;
            rows.Within(null);
        }
    }

    /// <summary>The list of the parts, with the values of the chosen one beside it.</summary>
    protected TableRow PartsAndValues(params StylePartEntry[] parts)
    {
        // A part that is left out or added again changes the rows at once, so what depends on them is shown again.
        PartList = new StylePartList(parts, key => rows.Text(key) == "Yes", (key, isOn) =>
        {
            rows.Type(key, isOn ? "Yes" : "No");
            ShowParts();
            rows.Within(key => PartList?.Shows(key) ?? true);
        }, ShowStyle);
        Scrollable values = new() { Content = Table(), Border = BorderType.None, ExpandContentWidth = false };
        return new TableRow(new TableLayout(new TableRow(new TableCell(PartList), new TableCell(values, true))) { Spacing = new Eto.Drawing.Size(8, 0) })
        { ScaleHeight = true };
    }

    /// <summary>Whether a toggle row is on now, as the user last set it.</summary>
    protected bool IsOn(string key) => rows.Text(key) == "Yes";

    /// <summary>The rows so far as a table.</summary>
    protected TableLayout Table() => rows.Table();

    /// <summary>Change the name of a value, or hide it where it does nothing.</summary>
    protected void Show(string key, string label, bool isVisible) => rows.Show(key, label, isVisible);

    protected void ShowAll() => rows.ShowAll();

    protected void HideAllBut(params string[] keys) => rows.HideAllBut(keys);

    protected void AddLength(string key, string label, Func<T, double> read, Func<T, double, T> write) => rows.AddLength(key, label, read, write);

    protected void AddNumber(string key, string label, Func<T, double> read, Func<T, double, T> write) => rows.AddNumber(key, label, read, write);

    protected void AddColour(string key, string label, Func<T, string?> read, Func<T, string, T> write) => rows.AddColour(key, label, read, write);

    /// <summary>A row with a control of its own. <paramref name="show"/> puts a style in it.</summary>
    protected void AddControl(string key, string label, Control control, Action<T?> show) =>
        rows.AddControl(key, label, control, show);

    protected void AddCount(string key, string label, Func<T, int> read, Func<T, int, T> write) => rows.AddCount(key, label, read, write);

    protected void AddToggle(string key, string label, Func<T, bool> read, Func<T, bool, T> write) => rows.AddToggle(key, label, read, write);

    protected DropDown AddChoice(string key, string label, IEnumerable<ProfileChoice> choices, Func<T, string?> read, Func<T, string, T> write) =>
        rows.AddChoice(key, label, choices, read, write);

    protected void AddText(
        string key, string label, Func<T, string> show, Func<T, string, T> write,
        (string Name, string Code)[]? codes = null, Func<string, string, string>? add = null, bool lines = false) => rows.AddText(key, label, show, write, codes, add, lines);

    protected static DropDown CodeList(string title, (string Name, string Code)[] codes, Action<string> choose) =>
        ValueRows<T>.CodeList(title, codes, choose);

    private void Change(T old, T next)
    {
        if (!ReferenceEquals(next, old))
        {
            TryChange(old, next);
        }
        ShowStyle();
    }
}
