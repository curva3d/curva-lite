using System.Text.Json;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The wall styles or the slab styles of a document. They are saved as a text of the document, so undo covers them. A
/// document without that text has the starting styles.
/// </summary>
internal sealed class StyleStore(RhinoDoc doc, ObjectKind kind)
{
    private static readonly StyleList StartingWalls = Starting("wall_styles");
    private static readonly StyleList StartingSlabs = Starting("slab_styles");

    private readonly DocumentText text = In(doc, kind);
    private string? saved = In(doc, kind).Value;

    /// <summary>The styles that the core has.</summary>
    public IReadOnlyList<LayerStyle> Styles { get; private set; } = Starting(kind).Styles;

    /// <summary>Whether Rhino changed the text: by undo, or by taking it over from an imported file.</summary>
    public bool IsTouched => text.Value != saved;

    /// <summary>The styles of a document, also when Curva Lite has no model of it yet.</summary>
    public static IReadOnlyList<LayerStyle> Of(RhinoDoc doc, ObjectKind kind = ObjectKind.Wall) =>
        Models.Find(doc)?.StylesOf(kind).Styles ?? Read(In(doc, kind).Value, kind).Styles;

    /// <summary>Read the text in the document.</summary>
    public StyleList Read()
    {
        saved = text.Value;
        return Read(saved, kind);
    }

    /// <summary>Remember what the core says.</summary>
    public void Track(StyleList? styles) => Styles = styles?.Styles ?? Styles;

    /// <summary>Save changed styles in the document. Without any, nothing changed.</summary>
    public void Write(StyleList? styles)
    {
        if (styles is null)
        {
            return;
        }
        text.Write(JsonSerializer.Serialize(styles, CoreSession.Names));
        saved = text.Value;
        Track(styles);
    }

    /// <summary>Take back what an import did to the text: objects bring the styles they need themselves.</summary>
    public void PutBack() => text.WriteUnrecorded(saved);

    private static DocumentText In(RhinoDoc doc, ObjectKind kind) => new(doc, $"{kind}Styles");

    private static StyleList Starting(string name) => CoreSession.Defaults.GetProperty(name).Deserialize<StyleList>(CoreSession.Names)!;

    private static StyleList Starting(ObjectKind kind) => kind == ObjectKind.Slab ? StartingSlabs : StartingWalls;

    private static StyleList Read(string? text, ObjectKind kind)
    {
        try
        {
            return text is not null && JsonSerializer.Deserialize<StyleList>(text, CoreSession.Names) is { Styles: not null } list
                && Array.TrueForAll(list.Styles, s => s is { Name: not null, Layers: not null })
                ? list
                : Starting(kind);
        }
        catch (JsonException)
        {
            // Damaged data. Objects have their style in their own record too.
            return Starting(kind);
        }
    }
}