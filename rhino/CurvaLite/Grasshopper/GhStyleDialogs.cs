using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.Gh;

/// <summary>Opens the wizard from the style list of a kind, and turns what it makes into a style.</summary>
internal static class GhStyleDialogs
{
    /// <summary>Which kinds can have a style from a Grasshopper file: columns and beams, which share their style.</summary>
    public static bool Supports(ObjectKind kind) => kind is ObjectKind.Column or ObjectKind.Beam;

    /// <summary>How tests answer the wizard instead of showing it.</summary>
    internal static Func<GhWizard, GhStyle?>? Show { get; set; }

    /// <summary>The style to add or change, or null when the wizard was cancelled.</summary>
    public static ProfileStyle? Run(RhinoDoc doc, ObjectKind kind, IEnumerable<string> used, ProfileStyle? old, Control? owner)
    {
        (string, GhStyle)? existing = old?.Grasshopper is { } gh ? (old.Name, gh) : null;
        string[] others = [.. used.Where(n => n != old?.Name)];
        using GhWizard wizard = new(doc, kind.Words(), existing, others);
        GhStyle? made = Show is { } test ? test(wizard) : wizard.ShowModal(owner);
        if (made is null)
        {
            return null;
        }
        return Basis(kind, wizard.Name, made, old);
    }

    /// <summary>The style of a kind that holds this definition. A beam's input called Length gets the length of each beam, so nobody else sets it.</summary>
    public static ProfileStyle Basis(ObjectKind kind, string name, GhStyle made, ProfileStyle? old = null)
    {
        ProfileStyle basis = old ?? (kind == ObjectKind.Beam
            ? new ProfileStyle("beam", name, new Profile("rectangle", 0.25, 0.5, 0.008, 0.012, 0.008), "reinforced_concrete", null)
            : new ProfileStyle("column", name, new Profile("rectangle", 0.3, 0.3, 0.008, 0.012, 0.008), "reinforced_concrete", 3.0));
        if (kind == ObjectKind.Beam)
        {
            made = made with { Inputs = [.. made.Inputs.Select(i => i.Name == BeamLength ? i with { Editable = "definition" } : i)] };
        }
        return basis with { Name = name, Grasshopper = made };
    }

    /// <summary>The input of a beam style that gets the length of the beam.</summary>
    public const string BeamLength = "Length";
}
