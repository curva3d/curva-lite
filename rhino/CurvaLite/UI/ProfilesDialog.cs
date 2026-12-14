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

    public ProfilesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        choices = draft.Profiles;
        AddChoice("profile", "Profile", choices.Kinds, s => s.Profile.Kind, (s, key) => s with { Profile = s.Profile with { Kind = key } });
        foreach ((string key, string label, Func<Profile, double> read, Func<Profile, double, Profile> write) in Sizes)
        {
            AddLength(key, label, s => read(s.Profile), (s, v) => s with { Profile = write(s.Profile, v) });
        }
        AddLength("height", "Height", s => s.Height ?? 0, (s, v) => s with { Height = v });
        AddChoice("material", "Material", choices.Materials, s => s.Material, (s, key) => s with { Material = key });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <summary>The sizes that are shown, with their names, for tests.</summary>
    internal IEnumerable<(string Label, string Value)> ShownSizes => Values.Where(s => s.Label is not ("Profile" or "Material"));

    /// <summary>Choose another kind of profile.</summary>
    internal void ChooseKind(string key) => Type("profile", key);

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
    }
}
