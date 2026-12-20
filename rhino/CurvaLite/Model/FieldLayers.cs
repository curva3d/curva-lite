using System.Text.Json.Nodes;

namespace CurvaLite;

/// <summary>
/// Tells the core on which Rhino layer each object is, so that a field limited to layers shows only there in tags, labels
/// and tables. Only what changed since last time is sent.
/// </summary>
internal sealed class FieldLayers(DocumentModel model)
{
    private readonly Dictionary<Guid, string> told = [];

    /// <summary>The layers that are not known to the core yet, as an edit of its texts. Null when nothing changed.</summary>
    public JsonObject? Differences()
    {
        JsonObject layers = [];
        foreach (Guid id in model.Objects.Keys)
        {
            string layer = model.Block(id) is { } block && model.Doc.Layers.FindIndex(block.Attributes.LayerIndex) is { } l ? l.FullPath : "";
            if (!told.TryGetValue(id, out string? known) ? layer != "" : known != layer)
            {
                layers[id.ToString()] = layer;
                told[id] = layer;
            }
        }
        foreach (Guid gone in told.Keys.Where(id => !model.Objects.ContainsKey(id)).ToArray())
        {
            told.Remove(gone);
        }
        return layers.Count == 0 ? null : layers;
    }

    /// <summary>Forget what was told: a new model knows nothing.</summary>
    public void Forget() => told.Clear();
}
