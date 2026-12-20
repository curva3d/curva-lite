using System.Runtime.CompilerServices;
using System.Text.Json;
using CurvaLite.Commands;
using CurvaLite.Core;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>
/// Which objects cut others from where they stand (interferences), so that the cut follows when they change. The ones that were
/// deleted are still named: the hole stays.
/// </summary>
internal static class CutterIndex
{
    private static readonly ConditionalWeakTable<DocumentModel, Cached> Known = [];

    private sealed class Cached
    {
        public int Revision = -1;
        public Dictionary<Guid, string> Stored = [];
    }

    /// <summary>What each object that cuts looked like when it was last read: the text that its cuts have.</summary>
    private static Dictionary<Guid, string> Stored(DocumentModel model)
    {
        Cached cached = Known.GetOrCreateValue(model);
        if (cached.Revision != model.Revision)
        {
            cached.Stored = [];
            foreach (Tracked known in model.Objects.Values.Where(t => t.Record.Text.Contains("\"cutter\"", StringComparison.Ordinal)))
            {
                using JsonDocument json = JsonDocument.Parse(known.Record.Text);
                foreach (CarriedSolid item in CarriedSolids.Of(json.RootElement, known.Frame)?.Items ?? [])
                {
                    if (item is { Way: CarriedSolids.Interfere, Cutter: { } cutter })
                    {
                        cached.Stored[cutter] = item.Solid;
                    }
                }
            }
            cached.Revision = model.Revision;
        }
        return cached.Stored;
    }

    public static bool IsCutter(DocumentModel model, Guid id) => Stored(model).ContainsKey(id);

    /// <summary>The edits that make the cuts follow the objects that cut, for those of these that moved or changed.</summary>
    public static System.Text.Json.Nodes.JsonObject[] Refresh(DocumentModel model, IEnumerable<Guid> touched)
    {
        Dictionary<Guid, string> stored = Stored(model);
        List<System.Text.Json.Nodes.JsonObject> edits = [];
        foreach (Guid id in touched.Distinct().Where(stored.ContainsKey))
        {
            // A cutter that is gone leaves its hole.
            if (model.Doc.Objects.FindId(id) is not { IsDeleted: false } item)
            {
                continue;
            }
            List<Rhino.Geometry.Brep> shape = SolidPicking.InModel(item);
            if (shape.Count == 0)
            {
                continue;
            }
            string blob = SolidBlob.Encode(shape, model.Units);
            if (blob != stored[id])
            {
                edits.Add(SolidEdits.RefreshCutter(id, blob, SolidsOnShape.Volume(shape, model.Units.Scale)));
            }
        }
        return [.. edits];
    }

    /// <summary>Those that the cuts of these objects are in.</summary>
    public static IEnumerable<Guid> Owners(DocumentModel model, IEnumerable<Guid> cutters)
    {
        HashSet<Guid> these = [.. cutters];
        return model.Objects.Where(o => o.Value.Record.Text.Contains("\"cutter\"", StringComparison.Ordinal)
            && these.Any(c => o.Value.Record.Text.Contains(c.ToString(), StringComparison.OrdinalIgnoreCase))).Select(o => o.Key);
    }
}
