using System.Text.Json;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The layer that new objects of each kind go to, as the document page chooses it. The choice is saved with the file, as a text of the document. Without a choice for a kind, its layer is the one that it has always had.
/// </summary>
internal static class HomeLayerChoice
{
    private const string Entry = "HomeLayers";

    /// <summary>The name of the layer that a kind goes to: the chosen one, or the one of today.</summary>
    public static string NameOf(RhinoDoc doc, ObjectKind kind) =>
        Chosen(doc).GetValueOrDefault(kind.Key()) is { Length: > 0 } name ? name : HomeLayers.Name(kind);

    /// <summary>The choices in the document, by the key of each kind. Empty when the page was never used.</summary>
    public static Dictionary<string, string> Chosen(RhinoDoc doc) =>
        new DocumentText(doc, Entry).Value is { } text
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(text) ?? [] : [];

    /// <summary>Save the choices of the page. An empty name takes the choice of a kind away.</summary>
    public static void Save(RhinoDoc doc, IReadOnlyDictionary<ObjectKind, string> names)
    {
        Dictionary<string, string> saved = [];
        foreach ((ObjectKind kind, string name) in names)
        {
            if (name.Trim() is { Length: > 0 } clean && clean != HomeLayers.Name(kind))
            {
                saved[kind.Key()] = clean;
            }
        }
        new DocumentText(doc, Entry).WriteUnrecorded(saved.Count == 0 ? null : JsonSerializer.Serialize(saved));
    }
}
