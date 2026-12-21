using CurvaLite.Core;

namespace CurvaLite.UI;

/// <summary>
/// A column of a table style as a row of the window. Its value is written as <c>width; space: area</c>: the first value is for
/// every kind of object, and the others for one kind each.
/// </summary>
internal sealed class TableColumnRow(TableColumn column, Action changed)
{
    /// <summary>What a column can show in its last row.</summary>
    public static readonly string[] Totals = ["none", "sum", "average", "count"];

    private TableColumn column = column;

    public TableColumn Column => column;

    public string Title
    {
        get => column.Title;
        set => Set(column with { Title = value });
    }

    public string Value
    {
        get => string.Join("; ", column.ByKind.Select(p => $"{p.Key}: {p.Value}").Prepend(column.Value));
        set => Set(Read(column, value));
    }

    /// <summary>What the column shows for every kind of object, by the plain name that the list has.</summary>
    public string Shows
    {
        get => ValueCodes.NameOf(column.Value);
        set => Set(column with { Value = ValueCodes.CodeOf(value) });
    }

    /// <summary>The same as an object, as a list cell wants it.</summary>
    public object ShowsCell
    {
        get => Shows;
        set => Shows = value as string ?? Shows;
    }

    /// <summary>What it shows for single kinds, written <c>window: height; space: area</c>.</summary>
    public string Others
    {
        get => string.Join("; ", column.ByKind.Select(p => $"{p.Key}: {p.Value}"));
        set => Set(Read(column with { ByKind = [] }, value));
    }

    public bool Unit
    {
        get => column.Unit;
        set => Set(column with { Unit = value });
    }

    public bool Comma
    {
        get => column.Comma;
        set => Set(column with { Comma = value });
    }

    /// <summary>An object, as a list cell wants it.</summary>
    public object Total
    {
        get => column.Total;
        set => Set(column with { Total = value as string ?? column.Total });
    }

    public bool TotalBorder
    {
        get => column.TotalBorder;
        set => Set(column with { TotalBorder = value });
    }

    public string TotalText
    {
        get => column.TotalText;
        set => Set(column with { TotalText = value });
    }

    /// <summary>The key of a line: the kind, and after a slash the style, which keeps its letters.</summary>
    private static string KindKey(string text)
    {
        string[] pieces = text.Split('/', 2);
        string kind = pieces[0].Trim().ToLowerInvariant().Replace(' ', '_');
        return pieces.Length == 1 ? kind : $"{kind}/{pieces[1].Trim()}";
    }

    /// <summary>A column with the value as it was typed.</summary>
    public static TableColumn Read(TableColumn column, string text)
    {
        string[] parts = [.. text.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0)];
        Dictionary<string, string> byKind = [];
        string first = column.Value;
        foreach (string part in parts)
        {
            int colon = part.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
            {
                first = part;
            }
            else
            {
                byKind[KindKey(part[..colon])] = part[(colon + 1)..].Trim();
            }
        }
        return column with { Value = first, ByKind = byKind };
    }

    private void Set(TableColumn next)
    {
        if (next != column)
        {
            column = next;
            changed();
        }
    }
}
