using System.Text.Json;
using System.Text.Json.Nodes;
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
        [ObjectKind.Wall, ObjectKind.Slab, ObjectKind.Roof, ObjectKind.Column, ObjectKind.Beam, ObjectKind.Window, ObjectKind.Door, ObjectKind.Opening, ObjectKind.Stair, ObjectKind.Railing, ObjectKind.CurtainWall, ObjectKind.Space, ObjectKind.Tag, ObjectKind.Table,
            ObjectKind.Guide, ObjectKind.OpeningElevation, ObjectKind.OwnProfile, ObjectKind.Furniture, ObjectKind.Element, ObjectKind.Annotation];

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

    /// <summary>Whether a document has a style that was made with Grasshopper.</summary>
    public static bool HasRemoved(RhinoDoc doc) => Kinds.Any(kind => HasRemoved(In(doc, kind).Value));

    /// <summary>The texts of the styles in a document, to give back after an import.</summary>
    public static string?[] Texts(RhinoDoc doc) => [.. Kinds.Select(kind => In(doc, kind).Value)];

    /// <summary>
    /// Rhino takes over the texts of an imported file where the document has none. Styles made with Grasshopper must not come
    /// along that way, because the document could not be read afterwards.
    /// </summary>
    public static void KeepRemovedOut(RhinoDoc doc, string?[] before)
    {
        foreach ((ObjectKind kind, string? text) in Kinds.Zip(before))
        {
            if (HasRemoved(In(doc, kind).Value) && !HasRemoved(text))
            {
                In(doc, kind).WriteUnrecorded(text);
            }
        }
    }

    private static bool HasRemoved(string? text)
    {
        try
        {
            return text?.Contains(RemovedStyles.Key, StringComparison.Ordinal) == true
                && JsonNode.Parse(text)?["styles"] is JsonArray styles && styles.Any(RemovedStyles.IsStyle);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Read the text in the document.</summary>
    public IStyleList Read()
    {
        saved = text.Value;
        return Read(saved, kind) ?? Starting[kind];
    }

    /// <summary>
    /// The same for the core. A style of 0.1.5 that was made with Grasshopper keeps a mark that says so, as nothing else here
    /// knows such a style: the core refuses the file then.
    /// </summary>
    public JsonNode? ReadForCore()
    {
        JsonNode? known = Edits.Json(Read());
        if (saved?.Contains(RemovedStyles.Key, StringComparison.Ordinal) == true && known?["styles"] is JsonArray styles
            && JsonNode.Parse(saved)?["styles"] is JsonArray written && written.Count == styles.Count)
        {
            foreach ((JsonNode? style, JsonNode? was) in styles.Zip(written))
            {
                if (style is JsonObject marked && RemovedStyles.IsStyle(was))
                {
                    marked[RemovedStyles.Key] = true;
                }
            }
        }
        return known;
    }

    /// <summary>Whether the document has the same styles, saved by the same version, as the core.</summary>
    public bool IsSaved(IStyleList styles) => Text(Read()) == Text(styles);

    /// <summary>Remember what the core says.</summary>
    public void Track(IStyleList? styles) => Styles = styles?.All ?? Styles;

    /// <summary>Save changed styles in the document. Without any, nothing changed.</summary>
    public void Write(IStyleList? styles)
    {
        if (styles is null)
        {
            return;
        }
        text.Write(Text(styles));
        saved = text.Value;
        Track(styles);
    }

    /// <summary>Take back what an import did to the text: objects bring the styles they need themselves.</summary>
    public void PutBack() => text.WriteUnrecorded(saved);

    private static string Text(IStyleList styles) => JsonSerializer.Serialize(styles, styles.GetType(), CoreSession.Names);

    private static DocumentText In(RhinoDoc doc, ObjectKind kind) => new(doc, $"{kind}Styles");

    /// <summary>The styles in a text, or null without one.</summary>
    private static IStyleList? Read(string? text, ObjectKind kind)
    {
        try
        {
            return text is null ? null : kind switch
            {
                ObjectKind.Column or ObjectKind.Beam => Read<ProfileList, ProfileStyle>(
                    text, s => s is { Of: not null, Name: not null, Profile.Kind: not null, Material: not null }),
                ObjectKind.Window => Read<WindowStyleList, WindowStyle>(
                    text, s => s is { Name: not null, Leaves.Length: > 0, FrameMaterial: not null }),
                ObjectKind.Door => Read<DoorStyleList, DoorStyle>(text, s => s is { Name: not null, Sizes.Length: > 0, GoesInto: not null }),
                ObjectKind.Opening => Read<OpeningStyleList, OpeningStyle>(text, s => s is { Name: not null, Sizes.Length: > 0, GoesInto: not null }),
                ObjectKind.Stair => Read<StairStyleList, StairStyle>(text, s => s is { Name: not null }),
                ObjectKind.Railing => Read<RailingStyleList, RailingStyle>(text, s => s is { Name: not null, Infill: not null }),
                ObjectKind.CurtainWall => Read<CurtainWallStyleList, CurtainWallStyle>(text, s => s is { Name: not null, Through: not null }),
                ObjectKind.Space => Read<SpaceStyleList, SpaceStyle>(text, s => s is { Name: not null, Hatch.Pattern: not null, Text: not null }),
                ObjectKind.Tag => Read<TagStyleList, TagStyle>(text, s => s is { Name: not null, Text: not null, Frame: not null }),
                ObjectKind.Table => Read<TableStyleList, TableStyle>(
                    text, s => s is { Name: not null, Kinds: not null, Columns: not null, Sort: not null, Group: not null, LineColour: not null }),
                ObjectKind.OpeningElevation => Read<ElevationStyleList, ElevationStyle>(text, s => s is { Name: not null, CutColour: not null }),
                ObjectKind.OwnProfile => Read<OwnProfileList, OwnProfile>(text, s => s is { Name: not null, Outer: not null }),
                ObjectKind.Guide => Read<GuideStyleList, GuideStyle>(
                    text, s => s is { Name: not null, TextDirection: not null, TextPlace: not null, Label: not null, Holds: not null, Shows: not null }),
                ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation => Read<FurnitureStyleList, FurnitureStyle>(
                    text, s => s is { Name: not null, Size.Length: 3, Origin.Length: 3, Blocks: not null }),
                _ => Read<StyleList, LayerStyle>(text, s => s is { Name: not null, Layers: not null }),
            };
        }
        catch (JsonException)
        {
            // Damaged data. Objects have their style in their own record too.
            return null;
        }
    }

    /// <summary>A list of styles, or null when one of them misses something.</summary>
    private static TList? Read<TList, TStyle>(string text, Predicate<TStyle> isWhole)
        where TList : class, IStyleList
        where TStyle : class, IStyle =>
        JsonSerializer.Deserialize<TList>(text, CoreSession.Names) is { All: { } all } list && all.All(s => isWhole((TStyle)s)) ? list : null;
}
