using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>What the windows of door and opening styles share: the list of named sizes, and what the style goes into.</summary>
/// <typeparam name="T">The kind of style.</typeparam>
internal abstract class HoleStylesDialog<T> : ValuesWindow<T>
    where T : class, IStyle
{
    /// <summary>Where the leaves stand in the frame, for a door style and a window style.</summary>
    protected static readonly ProfileChoice[] Places =
    [
        new("interior", "Interior", []), new("centre", "Centre", []), new("exterior", "Exterior", []),
    ];

    private readonly DropDown sizes = new();
    private int chosenSize;
    private readonly TableLayout styleInputs = new() { Spacing = new Eto.Drawing.Size(8, 4) };

    /// <summary>The inputs that a Grasshopper style sets for all its objects, with what their controls show, for tests.</summary>
    internal Dictionary<string, Control> StyleInputs { get; } = [];

    /// <summary>Shows the steps and answers the style they made; a test answers instead of the user.</summary>
    internal static Func<StyleWizard, IStyle?>? ShowSteps;

    /// <summary>What the steps of this kind of style ask, or null where there are none.</summary>
    protected virtual WizardQuestions? Questions => null;

    /// <inheritdoc/>
    protected override bool HasSteps => Questions is not null;

    /// <inheritdoc/>
    protected override IStyle? Steps(IStyle? existing)
    {
        if (Questions is not { } ask || (existing ?? Draft.Styles.FirstOrDefault()) is not { } start)
        {
            return null;
        }
        string[] others = [.. Draft.Styles.Select(s => s.Name).Where(n => n != existing?.Name)];
        using StyleWizard wizard = new(Draft.Doc, Draft.Kind.Words().ToLowerInvariant().TrimEnd('s'), ask,
            existing ?? start.Named(Draft.FreeName("New style")), existing is null, others, PreviewOf);
        return ShowSteps is { } test ? test(wizard) : wizard.ShowModal(this);
    }

    /// <summary>What an object of a style looks like that the window does not have yet.</summary>
    private Looks PreviewOf(IStyle style)
    {
        IStyle shown = style.Named(Draft.FreeName("Preview"));
        JsonObject settings = SettingField.Starting(Draft.Kind);
        settings["style"] = shown.Name;
        return Example.Of(Draft.Doc, Draft.Kind, settings, Edits.AddStyle(shown, Draft.Kind));
    }

    /// <summary>Asks whether to go on, with a text. A test answers it.</summary>
    internal Func<string, bool> Ask { get; set; } = text =>
        MessageBox.Show(text, "Curva Lite", MessageBoxButtons.YesNo, MessageBoxType.Question) == DialogResult.Yes;

    /// <summary>The keys of the values of the named sizes.</summary>
    protected static readonly string[] SizeKeys = ["size", "size_name", "size_width", "size_height", "size_buttons"];

    /// <summary>The keys of what the style goes into.</summary>
    protected static readonly string[] HostKeys = ["walls", "curtain_walls", "slabs", "roofs"];

    /// <summary>The row of the frame: deleting it asks first, and adding it again does not.</summary>
    protected void AddFrame(Func<T, bool> has, Func<T, bool, T> write) =>
        AddToggle("frame", "Frame", has, (s, v) => v || Ask("Leave the frame out of this style?") ? write(s, v) : s);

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
        AddControl("gh_inputs", "", styleInputs, _ => { });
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

    /// <summary>Whether the first size is the style's own, which has no name of its own and cannot be deleted.</summary>
    protected virtual bool FirstSizeStays => false;

    /// <summary>The named sizes of a style.</summary>
    protected abstract NamedSize[] SizesOf(T style);

    protected abstract T WithSizes(T style, NamedSize[] sizes);

    protected abstract GoesInto GoesOf(T style);

    protected abstract T WithGoes(T style, GoesInto goes);

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        ShowAll();
        base.ShowParts();
        foreach ((string key, string label) in new[] { ("walls", "Goes into walls"), ("curtain_walls", "Goes into curtain walls"), ("slabs", "Goes into slabs"), ("roofs", "Goes into roofs") })
        {
            Show(key, label, true);
        }
    }

    /// <inheritdoc/>
    protected override void AfterParts()
    {
        base.AfterParts();
        if (FirstSizeStays && chosenSize == 0)
        {
            Show("size_name", "Size name", false);
        }
        styleInputs.Rows.Clear();
        StyleInputs.Clear();
        if (Gh.GhStyleDialogs.Of(Current) is not { } gh)
        {
            Show("gh_inputs", "", false);
            return;
        }
        // As in VisualARQ, such a style has its attributes and its values only: no sizes, no geometry and no host.
        HideAllBut("gh_inputs");
        WithoutParts();
        foreach (Gh.GhInput input in gh.Listed.Where(i => i.Editable == "style"))
        {
            Control editor = Gh.GhEditors.Make(input, input.OfStyle, value =>
            {
                if (!IsLoading && Current is { } current && Gh.GhStyleDialogs.Of(current) is { } now)
                {
                    TryChange(current, Gh.GhStyleDialogs.With(current, now with { Inputs = [.. now.Inputs.Select(i => i.Name == input.Name ? i with { Value = value } : i)] }));
                }
            });
            styleInputs.Rows.Add(new TableRow(new Label { Text = input.Name }, new TableCell(editor, true)));
            StyleInputs[input.Name] = editor;
        }
        Say($"Made from the Grasshopper file {gh.FileName}. Press Edit to change its other parameters.");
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
        if (FirstSizeStays && chosenSize == 0)
        {
            Say("\u201cDefault\u201d is the style's own size and stays.");
            return;
        }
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
