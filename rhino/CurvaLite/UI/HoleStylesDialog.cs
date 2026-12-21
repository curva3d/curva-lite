using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>What the windows of door and opening styles share: the list of named sizes, and what the style goes into.</summary>
/// <typeparam name="T">The kind of style.</typeparam>
internal abstract class HoleStylesDialog<T> : ValuesWindow<T>
    where T : class, IStyle
{
    private readonly DropDown sizes = new();
    private int chosenSize;

    protected HoleStylesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        sizes.SelectedIndexChanged += (_, _) =>
        {
            if (!IsLoading && sizes.SelectedIndex >= 0)
            {
                chosenSize = sizes.SelectedIndex;
                ShowStyle();
            }
        };
        AddControl("size", "Size", sizes, s => ShowSizes(s is null ? [] : SizesOf(s)));
        AddText("size_name", "Size name", s => SizeOf(s).Name, (s, name) => WithSize(s, SizeOf(s) with { Name = name }));
        AddLength("size_width", "Width", s => SizeOf(s).Width, (s, v) => WithSize(s, SizeOf(s) with { Width = v }));
        AddLength("size_height", "Height", s => SizeOf(s).Height, (s, v) => WithSize(s, SizeOf(s) with { Height = v }));
        AddControl("size_buttons", "", ButtonRow.Of(ButtonRow.Button("Add size", AddSize), ButtonRow.Button("Delete size", DeleteSize)), _ => { });
        AddToggle("walls", "Goes into walls", s => GoesOf(s).Walls, (s, v) => WithGoes(s, GoesOf(s) with { Walls = v }));
        AddToggle("curtain_walls", "Goes into curtain walls", s => GoesOf(s).CurtainWalls, (s, v) => WithGoes(s, GoesOf(s) with { CurtainWalls = v }));
        AddToggle("slabs", "Goes into slabs", s => GoesOf(s).Slabs, (s, v) => WithGoes(s, GoesOf(s) with { Slabs = v }));
        AddToggle("roofs", "Goes into roofs", s => GoesOf(s).Roofs, (s, v) => WithGoes(s, GoesOf(s) with { Roofs = v }));
    }

    /// <summary>The named sizes of a style.</summary>
    protected abstract NamedSize[] SizesOf(T style);

    protected abstract T WithSizes(T style, NamedSize[] sizes);

    protected abstract GoesInto GoesOf(T style);

    protected abstract T WithGoes(T style, GoesInto goes);

    /// <summary>Whether the style says what it goes into: a window goes into walls only, and says nothing.</summary>
    protected virtual bool HasGoes => true;

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        foreach ((string key, string label) in new[] { ("walls", "Goes into walls"), ("curtain_walls", "Goes into curtain walls"), ("slabs", "Goes into slabs"), ("roofs", "Goes into roofs") })
        {
            Show(key, label, HasGoes);
        }
    }

    /// <summary>The size that is shown, by its place in the list.</summary>
    internal void SelectSize(int index)
    {
        chosenSize = index;
        ShowStyle();
    }

    /// <summary>Add a size that starts as a copy of the one that is shown.</summary>
    internal void AddSize()
    {
        if (Chosen is not { } style)
        {
            return;
        }
        NamedSize[] all = SizesOf(style);
        NamedSize copy = SizeOf(style) with { Name = FreeName(all, "New size") };
        chosenSize = all.Length;
        TryChange(style, WithSizes(style, [.. all, copy]));
        ShowStyle();
    }

    /// <summary>Delete the size that is shown. The last one stays.</summary>
    internal void DeleteSize()
    {
        if (Chosen is { } style && SizesOf(style).Length > 1)
        {
            int at = Math.Min(chosenSize, SizesOf(style).Length - 1);
            chosenSize = Math.Max(0, at - 1);
            TryChange(style, WithSizes(style, [.. SizesOf(style).Where((_, i) => i != at)]));
            ShowStyle();
        }
    }

    private NamedSize SizeOf(T style)
    {
        NamedSize[] all = SizesOf(style);
        return all[Math.Min(chosenSize, all.Length - 1)];
    }

    private T WithSize(T style, NamedSize size)
    {
        NamedSize[] all = SizesOf(style);
        int at = Math.Min(chosenSize, all.Length - 1);
        return WithSizes(style, [.. all.Select((s, i) => i == at ? size : s)]);
    }

    private static string FreeName(NamedSize[] all, string name)
    {
        string free = name;
        for (int number = 2; all.Any(s => s.Name.Equals(free, StringComparison.OrdinalIgnoreCase)); number++)
        {
            free = $"{name} {number}";
        }
        return free;
    }

    private void ShowSizes(NamedSize[] all)
    {
        chosenSize = Math.Min(chosenSize, Math.Max(0, all.Length - 1));
        sizes.Items.Clear();
        sizes.Items.AddRange(all.Select(s => new ListItem { Text = s.Name }));
        sizes.SelectedIndex = all.Length == 0 ? -1 : chosenSize;
    }
}
