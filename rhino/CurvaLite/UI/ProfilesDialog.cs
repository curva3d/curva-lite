using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the column styles or the beam styles, which have a profile. It only shows the sizes that its kind uses.</summary>
internal sealed class ProfilesDialog : ValuesWindow<ProfileStyle>
{
    private static readonly (string Key, string Label, Func<Profile, double> Read, Func<Profile, double, Profile> Write)[] Sizes =
    [
        ("width", "Width", p => p.Width, (p, v) => p with { Width = v }),
        ("depth", "Depth", p => p.Depth, (p, v) => p with { Depth = v }),
        ("web_thickness", "Web thickness", p => p.WebThickness, (p, v) => p with { WebThickness = v }),
        ("flange_thickness", "Flange thickness", p => p.FlangeThickness, (p, v) => p with { FlangeThickness = v }),
        ("wall_thickness", "Thickness", p => p.WallThickness, (p, v) => p with { WallThickness = v }),
    ];

    private readonly ProfileChoices choices;
    private readonly Dictionary<string, SteelSection> steel;

    /// <summary>The inputs of a Grasshopper style that the style sets for all its objects.</summary>
    private readonly TableLayout styleInputs = new() { Spacing = new Eto.Drawing.Size(6, 4) };

    public ProfilesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        choices = draft.Profiles;
        steel = draft.Sections.ToDictionary(x => x.Name);
        ProfileChoice[] named = [new("", "None, sizes of my own", []), .. draft.Sections.Select(x => new ProfileChoice(x.Name, x.Name, []))];
        AddChoice("section", "Steel section", named, s => s.Section ?? "", (s, key) => key == "" ? s with { Section = null } : Take(s, steel[key]));
        AddChoice("profile", "Profile", choices.Kinds, s => s.Profile.Kind, (s, key) => s with { Profile = s.Profile with { Kind = key }, Section = null, Own = null });
        var own = Draft.Model.StylesOf(ObjectKind.OwnProfile).Styles.OfType<OwnProfile>().ToArray();
        AddChoice("own", "Own profile", [new ProfileChoice("", "None", []), .. own.Select(o => new ProfileChoice(o.Name, o.Name, []))], s => s.Own?.Name ?? "", (s, key) => Own(s, own.FirstOrDefault(o => o.Name == key)));
        foreach ((string key, string label, Func<Profile, double> read, Func<Profile, double, Profile> write) in Sizes)
        {
            AddLength(key, label, s => read(s.Profile), (s, v) => s with { Profile = write(s.Profile, v), Section = null , Own = null });
        }
        AddLength("height", "Height", s => s.Height ?? 0, (s, v) => s with { Height = v });
        if (draft.Kind == ObjectKind.Column)
        {
            // Only a column can be drawn from blocks. The base point of the block stands on the point of the column.
            AddChoice("model_block", "Block for the model", BlockLibrary.Choices(doc), s => s.Blocks?.Model ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, true, key) });
            AddChoice("plan_block", "Block for plans", BlockLibrary.Choices(doc), s => s.Blocks?.Plan ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, false, key) });
        }
        AddChoice("material", "Material", choices.Materials, s => s.Material, (s, key) => s with { Material = key });
        Fill(Table(), new TableRow(styleInputs), new TableRow { ScaleHeight = true });
    }

    /// <summary>The style with an own profile, or without one. The width and depth of its profile are those of the outline.</summary>
    private static ProfileStyle Own(ProfileStyle style, OwnProfile? own)
    {
        if (own is null)
        {
            return style with { Own = null };
        }
        (double width, double depth) = own.Size();
        return style with { Own = own, Section = null, Profile = style.Profile with { Width = width, Depth = depth } };
    }

    /// <summary>The style with the kind and the sizes of a steel section. The name of the style stays.</summary>
    private static ProfileStyle Take(ProfileStyle style, SteelSection section) => style with { Profile = section.Profile, Section = section.Name, Own = null };

    /// <summary>The sizes that are shown, with their names, for tests.</summary>
    internal IEnumerable<(string Label, string Value)> ShownSizes => Values.Where(s => s.Label is not ("Profile" or "Material" or "Steel section" or "Own profile" or "Block for the model" or "Block for plans"));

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
        }
    }
}
