using System.Text.Json;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The styles of one kind of object in a document. They are saved as a text of the document, so undo covers them. A
/// document without that text has the starting styles.
/// </summary>
internal sealed class StyleStore(RhinoDoc doc, ObjectKind kind)
{
    /// <summary>The kinds of objects that have styles of their own.</summary>
    public static readonly ObjectKind[] Kinds =
        [ObjectKind.Wall, ObjectKind.Slab, ObjectKind.Column, ObjectKind.Beam, ObjectKind.Window, ObjectKind.Stair, ObjectKind.Railing, ObjectKind.CurtainWall];

    private static readonly Dictionary<ObjectKind, IStyleList> Starting = Kinds.ToDictionary(
        k => k, k => Read(CoreSession.Defaults.GetProperty($"{k.Key()}_styles").GetRawText(), k) ?? throw new InvalidOperationException());

    private readonly DocumentText text = In(doc, kind);
    private string? saved = In(doc, kind).Value;

    public ObjectKind Kind => kind;

    /// <summary>How the core names this list.</summary>
    public string Name => kind == ObjectKind.Wall ? "styles" : $"{kind.Key()}_styles";

    /// <summary>The styles that the core has.</summary>
    public IReadOnlyList<IStyle> Styles { get; private set; } = Starting[kind].All;

    /// <summary>Whether Rhino changed the text: by undo, or by taking it over from an imported file.</summary>
    public bool IsTouched => text.Value != saved;

    /// <summary>The styles of walls or slabs in a document, also when Curva Lite has no model of it yet.</summary>
    public static IReadOnlyList<LayerStyle> Of(RhinoDoc doc, ObjectKind kind = ObjectKind.Wall) => [.. AllOf(doc, kind).OfType<LayerStyle>()];

    /// <summary>The same for a kind of object with any styles.</summary>
    public static IReadOnlyList<IStyle> AllOf(RhinoDoc doc, ObjectKind kind) =>
        Models.Find(doc)?.StylesOf(kind).Styles ?? (Read(In(doc, kind).Value, kind) ?? Starting[kind]).All;

    /// <summary>Read the text in the document.</summary>
    public IStyleList Read()
    {
        saved = text.Value;
        return Read(saved, kind) ?? Starting[kind];
    }

    /// <summary>Remember what the core says.</summary>
    public void Track(IStyleList? styles) => Styles = styles?.All ?? Styles;

    /// <summary>Save changed styles in the document. Without any, nothing changed.</summary>
    public void Write(IStyleList? styles)
    {
        if (styles is null)
        {
            return;
        }
        text.Write(JsonSerializer.Serialize(styles, styles.GetType(), CoreSession.Names));
        saved = text.Value;
        Track(styles);
    }

    /// <summary>Take back what an import did to the text: objects bring the styles they need themselves.</summary>
    public void PutBack() => text.WriteUnrecorded(saved);

    private static DocumentText In(RhinoDoc doc, ObjectKind kind) => new(doc, $"{kind}Styles");

    /// <summary>The styles in a text, or null without one.</summary>
    private static IStyleList? Read(string? text, ObjectKind kind)
    {
        try
        {
            if (text is null)
            {
                return null;
            }
            if (kind is ObjectKind.Column or ObjectKind.Beam)
            {
                return JsonSerializer.Deserialize<ProfileList>(text, CoreSession.Names) is { Styles: not null } profiles
                    && Array.TrueForAll(profiles.Styles, s => s is { Of: not null, Name: not null, Profile.Kind: not null, Material: not null })
                    ? profiles : null;
            }
            if (kind == ObjectKind.Window)
            {
                return JsonSerializer.Deserialize<WindowStyleList>(text, CoreSession.Names) is { Styles: not null } windows
                    && Array.TrueForAll(windows.Styles, s => s is { Name: not null, Leaves.Length: > 0, FrameMaterial: not null })
                    ? windows : null;
            }
            if (kind == ObjectKind.Stair)
            {
                return JsonSerializer.Deserialize<StairStyleList>(text, CoreSession.Names) is { Styles: not null } stairs
                    && Array.TrueForAll(stairs.Styles, s => s is { Name: not null }) ? stairs : null;
            }
            if (kind == ObjectKind.Railing)
            {
                return JsonSerializer.Deserialize<RailingStyleList>(text, CoreSession.Names) is { Styles: not null } railings
                    && Array.TrueForAll(railings.Styles, s => s is { Name: not null, Infill: not null }) ? railings : null;
            }
            if (kind == ObjectKind.CurtainWall)
            {
                return JsonSerializer.Deserialize<CurtainWallStyleList>(text, CoreSession.Names) is { Styles: not null } walls
                    && Array.TrueForAll(walls.Styles, s => s is { Name: not null, Through: not null }) ? walls : null;
            }
            return JsonSerializer.Deserialize<StyleList>(text, CoreSession.Names) is { Styles: not null } list
                && Array.TrueForAll(list.Styles, s => s is { Name: not null, Layers: not null })
                ? list : null;
        }
        catch (JsonException)
        {
            // Damaged data. Objects have their style in their own record too.
            return null;
        }
    }
}
