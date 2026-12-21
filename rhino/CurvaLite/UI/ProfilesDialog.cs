using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the column styles or the beam styles, which have a profile. It only shows the sizes that its kind uses.</summary>
internal sealed class ProfilesDialog : ValuesWindow<ProfileStyle>
{
    private static readonly (string Key, string Label, Func<ProfileSize, double> Read, Func<ProfileSize, double, ProfileSize> Write)[] Sizes =
    [
        ("width", "Width", p => p.Width, (p, v) => p with { Width = v }),
        ("depth", "Depth", p => p.Depth, (p, v) => p with { Depth = v }),
        ("web_thickness", "Web thickness", p => p.WebThickness, (p, v) => p with { WebThickness = v }),
        ("flange_thickness", "Flange thickness", p => p.FlangeThickness, (p, v) => p with { FlangeThickness = v }),
        ("wall_thickness", "Thickness", p => p.WallThickness, (p, v) => p with { WallThickness = v }),
    ];

    private readonly ProfileChoices choices;
    private readonly DropDown sizeList = new();
    private int chosenSize;
    private readonly Dictionary<string, SteelSection> steel;

    /// <summary>The inputs of a Grasshopper style that the style sets for all its objects.</summary>
    private readonly TableLayout styleInputs = new() { Spacing = new Eto.Drawing.Size(6, 4) };

    public ProfilesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        choices = draft.Profiles;
        AddChoice("profile", "Profile", choices.Kinds, s => s.Profile.Kind, (s, key) => WithKind(s, key) with { Own = null });
        OwnProfile[] own = [.. draft.Model.StylesOf(ObjectKind.OwnProfile).Styles.OfType<OwnProfile>()];
        AddChoice("own", "Own profile", [new ProfileChoice("", "None", []), .. own.Select(o => new ProfileChoice(o.Name, o.Name, []))], s => s.Own?.Name ?? "", (s, key) => Own(s, own.FirstOrDefault(o => o.Name == key)));
        sizeList.SelectedIndexChanged += (_, _) =>
        {
            if (!IsLoading && sizeList.SelectedIndex >= 0)
            {
                SelectSize(sizeList.SelectedIndex);
            }
        };
        AddControl("size", "Size", sizeList, ShowSizes);
        AddText("size_name", "Size name", s => SizeOf(s).Name, (s, name) => WithSize(s, SizeOf(s) with { Name = name }));
        AddControl("size_buttons", "", ButtonRow.Of(ButtonRow.Button("Add size", AddSize), ButtonRow.Button("Delete size", DeleteSize)), _ => { });
        steel = draft.Sections.ToDictionary(x => x.Name);
        ProfileChoice[] named = [new("", "None, sizes of my own", []), .. draft.Sections.Select(x => new ProfileChoice(x.Name, x.Name, []))];
        AddChoice("section", "Steel section", named, s => SizeOf(s).Section ?? "",
            (s, key) => key == "" ? WithSize(s, SizeOf(s) with { Section = null }) : Take(s, steel[key]));
        foreach ((string key, string label, Func<ProfileSize, double> read, Func<ProfileSize, double, ProfileSize> write) in Sizes)
        {
            AddLength(key, label, s => read(SizeOf(s)), (s, v) => WithSize(s, write(SizeOf(s), v) with { Section = null }));
        }
        AddLength("height", "Height", s => s.Height ?? 0, (s, v) => s with { Height = v });
        if (draft.Kind == ObjectKind.Column)
        {
            // Only a column can be drawn from blocks. The base point of the block stands on the point of the column.
            AddChoice("model_block", "Block for the model", BlockLibrary.Choices(doc), s => s.Blocks?.Model ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, true, key) });
            AddChoice("plan_block", "Block for plans", BlockLibrary.Choices(doc), s => s.Blocks?.Plan ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, false, key) });
            // Off in the starting styles and in old ones. Switched on it starts at 20 mm, and has a section style and a layer of its own.
            AddToggle("coating", "Coating", s => s.Coating is not null, (s, on) => s with { Coating = on ? 0.02 : null });
            AddLength("coating_thickness", "Coating thickness", s => s.Coating ?? 0.02, (s, v) => s with { Coating = v });
        }
        AddChoice("material", "Material", choices.Materials, s => s.Material, (s, key) => s with { Material = key });
        Fill(Table(), new TableRow(styleInputs), new TableRow { ScaleHeight = true });
    }

    /// <summary>The style with an own profile, or without one. The shown size takes the width and depth of the outline.</summary>
    private ProfileStyle Own(ProfileStyle style, OwnProfile? own)
    {
        if (own is null)
        {
            return style with { Own = null };
        }
        (double width, double depth) = own.Size();
        ProfileSize size = SizeOf(style);
        return WithSize(style, size with { Width = width, Depth = depth, Section = null }) with { Own = own };
    }

    /// <summary>The style with the shown size as that of a steel section, and with the kind of its profile. All names stay.</summary>
    private ProfileStyle Take(ProfileStyle style, SteelSection section)
    {
        (string kind, double width, double depth, double web, double flange, double wall) = section.Profile;
        ProfileStyle right = kind == style.Profile.Kind ? style : WithKind(style, kind);
        return WithSize(right, new(SizeOf(right).Name, width, depth, web, flange, wall, section.Name));
    }

    /// <summary>The style with another kind of profile. All its sizes have that one, so none is that of a steel section any more.</summary>
    private static ProfileStyle WithKind(ProfileStyle style, string kind) =>
        (style with { Profile = style.Profile with { Kind = kind } }).WithSizes([.. style.AllSizes.Select(s => s with { Section = null })]);

    /// <summary>The sizes that are shown, with their names, for tests.</summary>
    internal IEnumerable<(string Label, string Value)> ShownSizes => Values.Where(s => s.Label is not ("Profile" or "Material" or "Size" or "Size name" or "Steel section" or "Own profile" or "Block for the model" or "Block for plans" or "Coating" or "Coating thickness" or ""));

    /// <summary>The names of the sizes of the style, for tests.</summary>
    internal IEnumerable<string> SizeNames => Chosen?.AllSizes.Select(s => s.Name) ?? [];

    /// <summary>The inputs that the style sets, with what their controls show, for tests.</summary>
    internal Dictionary<string, Control> StyleInputs { get; } = [];

    /// <summary>Show the inputs that the chosen Grasshopper style sets for all its objects, and change the style when one is changed.</summary>
    private void ShowStyleInputs()
    {
        styleInputs.Rows.Clear();
        StyleInputs.Clear();
        if (Chosen is not { Grasshopper: { } gh } style)
        {
            return;
        }
        foreach (Gh.GhInput input in gh.Inputs.Where(i => i.Editable == "style"))
        {
            Control editor = Gh.GhEditors.Make(input, input.OfStyle, value =>
            {
                if (!IsLoading && Chosen is { Grasshopper: { } now } current)
                {
                    TryChange(current, current with { Grasshopper = now with { Inputs = [.. now.Inputs.Select(i => i.Name == input.Name ? i with { Value = value } : i)] } });
                }
            });
            styleInputs.Rows.Add(new TableRow(new Label { Text = input.Name }, new TableCell(editor, true)));
            StyleInputs[input.Name] = editor;
        }
    }

    /// <summary>Choose another kind of profile.</summary>
    internal void ChooseKind(string key) => Type("profile", key);

    /// <summary>Choose a steel section by its name.</summary>
    internal void ChooseSection(string name) => Type("section", name);

    internal void ChooseMaterial(string key) => Type("material", key);

    /// <summary>Show the size at this place in the list.</summary>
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
        ProfileSize[] all = style.AllSizes;
        string name = "New size";
        for (int number = 2; all.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); number++)
        {
            name = $"New size {number}";
        }
        ProfileSize copy = SizeOf(style) with { Name = name };
        chosenSize = all.Length;
        TryChange(style, style.WithSizes([.. all, copy]));
        ShowStyle();
    }

    /// <summary>Delete the size that is shown. The last one stays.</summary>
    internal void DeleteSize()
    {
        if (Chosen is { AllSizes: { Length: > 1 } all } style)
        {
            int at = Math.Min(chosenSize, all.Length - 1);
            chosenSize = Math.Max(0, at - 1);
            TryChange(style, style.WithSizes([.. all.Where((_, i) => i != at)]));
            ShowStyle();
        }
    }

    private ProfileSize SizeOf(ProfileStyle style) => style.AllSizes[Math.Min(chosenSize, style.AllSizes.Length - 1)];

    private ProfileStyle WithSize(ProfileStyle style, ProfileSize size)
    {
        int at = Math.Min(chosenSize, style.AllSizes.Length - 1);
        return style.WithSizes([.. style.AllSizes.Select((s, i) => i == at ? size : s)]);
    }

    private void ShowSizes(ProfileStyle? style)
    {
        ProfileSize[] all = style?.AllSizes ?? [];
        chosenSize = Math.Min(chosenSize, Math.Max(0, all.Length - 1));
        sizeList.Items.Clear();
        sizeList.Items.AddRange(all.Select(s => new ListItem { Text = s.Name }));
        sizeList.SelectedIndex = all.Length == 0 ? -1 : chosenSize;
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        string[] used = choices.Kinds.FirstOrDefault(k => k.Key == Chosen?.Profile.Kind)?.Sizes ?? [];
        // A round profile has one size across.
        bool isRound = used.Contains("width") && !used.Contains("depth");
        foreach ((string key, string label, _, _) in Sizes)
        {
            Show(key, isRound && key == "width" ? "Diameter" : label, used.Contains(key));
        }
        Show("height", "Height", Chosen?.Height is not null);
        bool hasSizes = Chosen?.Grasshopper is null;
        Show("size", "Size", hasSizes);
        Show("size_name", "Size name", hasSizes);
        Show("size_buttons", "", hasSizes);
        Show("section", "Steel section", hasSizes);
        if (Chosen?.Grasshopper is { } gh)
        {
            // The shape comes from the definition: its parameters are in the wizard.
            foreach ((string key, string label, _, _) in Sizes)
            {
                Show(key, label, false);
            }
            Show("height", "Height", false);
            Show("profile", "Profile", false);
            Say($"Made from the Grasshopper file {gh.FileName}. Press Edit to change its other parameters.");
        }
        ShowStyleInputs();
        if (Draft.Kind == ObjectKind.Column)
        {
            Show("model_block", "Block for the model", true);
            Show("plan_block", "Block for plans", true);
            Show("coating", "Coating", true);
            Show("coating_thickness", "Coating thickness", Chosen?.Coating is not null);
        }
    }
}
