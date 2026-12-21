using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The attributes of one part of a style, or of the whole.</summary>
/// <param name="IsPart">Whether it is a part, which can look like its style.</param>
/// <param name="All">Those that come from somewhere else than they start with.</param>
internal sealed record LookSet(bool IsPart, Dictionary<string, Choice> All)
{
    public Choice Of(string attribute) => All.GetValueOrDefault(attribute)
        ?? new Choice(IsPart && attribute != LookName.Material ? Choice.ByParent : Choice.ByObject);

    public LookSet With(string attribute, Choice choice) => this with { All = new Dictionary<string, Choice>(All) { [attribute] = choice } };
}

/// <summary>
/// The tab with how the objects of a style look: choose the whole or a part, and say for each attribute where it comes from.
/// </summary>
internal sealed class AttributesPage : Panel
{
    /// <summary>The section style that one starts with when it gets one of its own.</summary>
    private static readonly SectionLook Solid = new("Solid", 1, 0, null, null, true, null, null, 1);

    private readonly RhinoDoc doc;
    private readonly ObjectKind kind;
    private readonly IReadOnlyList<IStyle> styles;
    private readonly Func<IStyle?> current;
    private readonly Action<IStyle, IStyle> change;
    private readonly DropDown parts = new();
    private readonly Panel table = new();
    private readonly ValueRows<LookSet> whole, part;
    private StylePart[] shown = [];

    /// <param name="doc">The document, for its layers, materials and line types.</param>
    /// <param name="kind">What the styles are for.</param>
    /// <param name="styles">The styles when the window opens.</param>
    /// <param name="current">The style that is shown, or null while the window is being filled.</param>
    /// <param name="change">Take over what the user made of it.</param>
    public AttributesPage(RhinoDoc doc, ObjectKind kind, IReadOnlyList<IStyle> styles, Func<IStyle?> current, Action<IStyle, IStyle> change)
    {
        (this.doc, this.kind, this.styles, this.current, this.change) = (doc, kind, styles, current, change);
        (whole, part) = (Rows(false), Rows(true));
        parts.SelectedIndexChanged += (_, _) =>
        {
            if (current() is { } style)
            {
                ShowRows(style);
            }
        };
        Content = new TableLayout(
            new TableRow(new TableLayout(new TableRow(
                new Label { Text = "Of", VerticalAlignment = VerticalAlignment.Center }, new TableCell(parts, true)))
            { Spacing = new Size(6, 0) }),
            new TableRow(new Scrollable { Content = table, Padding = new Padding(0, 0, 8, 0), Border = BorderType.None, Size = new Size(380, 340), ExpandContentHeight = false })
            { ScaleHeight = true })
        { Spacing = new Size(6, 8) };
    }

    /// <summary>What the user can choose attributes of, for tests.</summary>
    internal IEnumerable<string> Parts => shown.Select(p => p.Label);

    /// <summary>The values that are shown, for tests.</summary>
    internal IEnumerable<(string Label, string Value)> Values => Active.Values;

    private StylePart Part => shown[Math.Max(parts.SelectedIndex, 0)];

    private ValueRows<LookSet> Active => Part.Name.Length > 0 ? part : whole;

    /// <summary>Choose a part by its name. Empty is the whole.</summary>
    internal void Choose(string name) => parts.SelectedIndex = Array.FindIndex(shown, p => p.Name == name);

    /// <summary>Choose where an attribute comes from, or give it a value.</summary>
    internal void Type(string key, string text) => Active.Type(key, text);

    /// <summary>Show the attributes of a style. The same part stays chosen when it has it.</summary>
    public void Show(IStyle? style)
    {
        int before = Math.Max(parts.SelectedIndex, 0);
        shown = [new StylePart("", "Whole object"), .. style?.Parts() ?? []];
        if (!parts.Items.Select(i => i.Text).SequenceEqual(shown.Select(p => p.Label)))
        {
            parts.Items.Clear();
            parts.Items.AddRange(shown.Select(p => new ListItem { Text = p.Label }));
        }
        parts.SelectedIndex = before < shown.Length ? before : 0;
        ShowRows(style);
    }

    private void ShowRows(IStyle? style)
    {
        ValueRows<LookSet> rows = Active;
        LookSet? set = style is null ? null : new LookSet(Part.Name.Length > 0, style.Looks(Part.Name));
        rows.Show(set);
        void Own(string attribute, string label) => rows.Show($"{attribute}_own", label, set?.Of(attribute).From == Choice.Own);
        Own(LookName.Layer, "Name of the layer");
        Own(LookName.Colour, "");
        Own(LookName.LineTypeScale, "");
        Own(LookName.PrintColour, "");
        Own(LookName.PrintWidth, "Width in mm");
        Own(LookName.Isocurves, "Isocurves per face");
        if (HasBody)
        {
            ShowSection(rows, set?.Of(LookName.SectionStyle).Section);
        }
        table.Content = Table(rows);
    }

    private readonly Dictionary<ValueRows<LookSet>, TableLayout> tables = [];

    private TableLayout Table(ValueRows<LookSet> rows) => tables.TryGetValue(rows, out TableLayout? made) ? made : tables[rows] = rows.Table();

    private static void ShowSection(ValueRows<LookSet> rows, SectionLook? own)
    {
        bool hasLines = own is { Pattern.Length: > 0 } && own.Pattern != "Solid";
        rows.Show("pattern", "Hatch", own is not null);
        rows.Show("pattern_scale", "Hatch scale", hasLines);
        rows.Show("pattern_turn", "Hatch turn, in degrees", hasLines);
        rows.Show("has_pattern_colour", "Hatch has own colour", own is { Pattern.Length: > 0 });
        rows.Show("pattern_colour", "Hatch colour", own?.Colour is not null);
        rows.Show("has_background", "Colour behind hatch", own is not null);
        rows.Show("background", "", own?.Background is not null);
        rows.Show("outline", "Outline", own is not null);
        rows.Show("has_outline_colour", "Outline has own colour", own is { Outline: true });
        rows.Show("outline_colour", "Outline colour", own is { Outline: true, OutlineColour: not null });
        rows.Show("outline_line_type", "Outline line type", own is { Outline: true });
        rows.Show("outline_width", "Outline width, times", own is { Outline: true });
    }

    /// <summary>Whether the objects are solids, which have a material and can be cut.</summary>
    private bool HasBody => kind is not (ObjectKind.Space or ObjectKind.Tag or ObjectKind.Guide or ObjectKind.Table);

    private ValueRows<LookSet> Rows(bool isPart)
    {
        ValueRows<LookSet> rows = new(doc, () => current() is { } style ? new LookSet(isPart, style.Looks(Part.Name)) : null, Change);
        Source(rows, isPart, LookName.Layer, "Layer", [new(Choice.Own, "A layer", [])], HomeLayers.Name(kind));
        rows.AddText($"{LookName.Layer}_own", "", s => s.Of(LookName.Layer).Text ?? "", (s, v) => s.With(LookName.Layer, Choice.Of(v.Trim())),
            [.. doc.Layers.Where(l => !l.IsDeleted).Select(l => (l.FullPath, l.FullPath))], (_, path) => path);
        Source(rows, isPart, LookName.Visible, "Visible", [ByLayer, new(Choice.Hidden, "Hidden", [])], null);
        if (HasBody)
        {
            Named(rows, isPart, LookName.Material, "Material", PartLooks.MaterialNames(doc));
        }
        ProfileChoice own = new(Choice.Own, "Own colour", []), byMaterial = new(Choice.ByMaterial, "By material", []);
        ProfileChoice[] ofMaterial = HasBody ? [byMaterial] : [];
        Source(rows, isPart, LookName.Colour, "Colour", [ByLayer, .. ofMaterial, own], "#000000");
        Colour(rows, LookName.Colour);
        Named(rows, isPart, LookName.LineType, "Line type", LineTypes());
        Source(rows, isPart, LookName.LineTypeScale, "Line type scale", [new(Choice.Own, "A number", [])], 1.0);
        Number(rows, LookName.LineTypeScale);
        Source(rows, isPart, LookName.PrintColour, "Print colour", [ByLayer, .. ofMaterial, new(Choice.ByDisplay, "By display", []), own], "#000000");
        Colour(rows, LookName.PrintColour);
        Source(rows, isPart, LookName.PrintWidth, "Print width",
            [ByLayer, new(Choice.Default, "Default", []), new(Choice.Hairline, "Hairline", []), new(Choice.NoPrint, "No print", []), new(Choice.Own, "A width", [])], 0.25);
        Number(rows, LookName.PrintWidth);
        Source(rows, isPart, LookName.Isocurves, "Isocurves", [new(Choice.Own, "On, with a density", [])], 0.0);
        Number(rows, LookName.Isocurves);
        if (HasBody)
        {
            Source(rows, isPart, LookName.SectionStyle, "Section style",
                [ByLayer, new(Choice.ByClippingPlane, "By clipping plane", []), new(Choice.Own, "Custom", [])], Solid);
            Section(rows);
        }
        return rows;
    }

    private static ProfileChoice ByLayer => new(Choice.ByLayer, "By layer", []);

    /// <summary>The names of the line types in the document, with the one that Rhino always has.</summary>
    private IEnumerable<string> LineTypes() =>
        doc.Linetypes.Where(l => !l.IsDeleted).Select(l => l.Name).Prepend(doc.Linetypes.ContinuousLinetypeName).Distinct();

    private static ProfileChoice[] Starts(bool isPart) => isPart
        ? [new(Choice.ByParent, "By parent", []), new(Choice.ByObject, "By object", [])] : [new(Choice.ByObject, "By object", [])];

    /// <summary>A list of where an attribute can come from.</summary>
    /// <param name="start">The value that it starts with when it gets one of its own.</param>
    private static void Source(ValueRows<LookSet> rows, bool isPart, string attribute, string label, ProfileChoice[] more, object? start) =>
        rows.AddChoice(attribute, label, [.. Starts(isPart), .. more], s => s.Of(attribute).From,
            (s, from) => s.With(attribute, from == Choice.Own ? Choice.Of(start) : new Choice(from)));

    /// <summary>The same for an attribute whose own values are things in the document with a name. They are in the list itself.</summary>
    private void Named(ValueRows<LookSet> rows, bool isPart, string attribute, string label, IEnumerable<string> names)
    {
        const string Mark = "own:";
        // A style can name one that this document does not have.
        IEnumerable<string> used = styles.SelectMany(s => s.Parts().Select(p => p.Name).Prepend("").Select(p => s.Looks(p).GetValueOrDefault(attribute)?.Text)).OfType<string>();
        rows.AddChoice(attribute, label, [.. Starts(isPart), ByLayer, .. names.Union(used).Select(n => new ProfileChoice(Mark + n, n, []))],
            s => s.Of(attribute) is { From: Choice.Own } own ? Mark + own.Text : s.Of(attribute).From,
            (s, key) => s.With(attribute, key.StartsWith(Mark, StringComparison.Ordinal) ? Choice.Of(key[Mark.Length..]) : new Choice(key)));
    }

    private static void Colour(ValueRows<LookSet> rows, string attribute) => rows.AddColour($"{attribute}_own", "",
        s => s.Of(attribute).Text, (s, v) => s.With(attribute, Choice.Of(v)));

    private static void Number(ValueRows<LookSet> rows, string attribute) => rows.AddNumber($"{attribute}_own", "",
        s => s.Of(attribute).Number ?? 0, (s, v) => s.With(attribute, Choice.Of(v)));

    private void Section(ValueRows<LookSet> rows)
    {
        const string None = "none", Same = "same", Grey = "#c8c8c8", Black = "#000000";
        static SectionLook Of(LookSet s) => s.Of(LookName.SectionStyle).Section ?? Solid;
        static LookSet With(LookSet s, SectionLook look) => s.With(LookName.SectionStyle, Choice.Of(look));
        rows.AddChoice("pattern", "Hatch", [new(None, "None", []), .. SpaceShape.PatternNames(doc).Select(p => new ProfileChoice(p, p, []))],
            s => Of(s).Pattern is { Length: > 0 } name ? name : None, (s, key) => With(s, Of(s) with { Pattern = key == None ? "" : key }));
        rows.AddNumber("pattern_scale", "", s => Of(s).Scale, (s, v) => With(s, Of(s) with { Scale = v }));
        rows.AddNumber("pattern_turn", "", s => Of(s).Rotation, (s, v) => With(s, Of(s) with { Rotation = v }));
        rows.AddToggle("has_pattern_colour", "", s => Of(s).Colour is not null, (s, v) => With(s, Of(s) with { Colour = v ? Black : null }));
        rows.AddColour("pattern_colour", "", s => Of(s).Colour, (s, v) => With(s, Of(s) with { Colour = v }));
        rows.AddToggle("has_background", "", s => Of(s).Background is not null, (s, v) => With(s, Of(s) with { Background = v ? Grey : null }));
        rows.AddColour("background", "", s => Of(s).Background, (s, v) => With(s, Of(s) with { Background = v }));
        rows.AddToggle("outline", "", s => Of(s).Outline, (s, v) => With(s, Of(s) with { Outline = v }));
        rows.AddToggle("has_outline_colour", "", s => Of(s).OutlineColour is not null, (s, v) => With(s, Of(s) with { OutlineColour = v ? Black : null }));
        rows.AddColour("outline_colour", "", s => Of(s).OutlineColour, (s, v) => With(s, Of(s) with { OutlineColour = v }));
        rows.AddChoice("outline_line_type", "", [new(Same, "As the object", []), .. LineTypes().Select(l => new ProfileChoice(l, l, []))],
            s => Of(s).OutlineLineType ?? Same, (s, key) => With(s, Of(s) with { OutlineLineType = key == Same ? null : key }));
        rows.AddNumber("outline_width", "", s => Of(s).OutlineWidth, (s, v) => With(s, Of(s) with { OutlineWidth = v }));
    }

    private void Change(LookSet old, LookSet next)
    {
        if (current() is { } style && !ReferenceEquals(old, next))
        {
            change(style, style.With(Part.Name, next.All));
        }
    }
}
