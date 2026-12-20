using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The edits of the solids that objects carry.</summary>
internal static class SolidEdits
{
    /// <summary>Give an object a solid. For a way that is not <c>base</c> and not <c>interfere</c> the solid is in the frame of the object.</summary>
    public static JsonObject Item(Guid object_, Guid id, string way, string blob, double volume, Guid? cutter = null, double[]? size = null)
    {
        JsonObject solid = new() { ["id"] = id.ToString(), ["way"] = way, ["solid"] = blob, ["volume"] = volume };
        if (cutter is { } c)
        {
            solid["cutter"] = c.ToString();
        }
        if (size is not null)
        {
            solid["size"] = Edits.Numbers(size);
        }
        return new JsonObject { ["object"] = object_.ToString(), ["solid"] = solid };
    }

    public static JsonObject Attach(IEnumerable<JsonObject> items) => new() { ["do"] = "attach_solids", ["items"] = new JsonArray([.. items]) };

    public static JsonObject Extract(IEnumerable<Guid> objects, IEnumerable<Guid>? which) => new()
    {
        ["do"] = "extract_solids",
        ["objects"] = Edits.Ids(objects),
        ["which"] = which is null ? null : Edits.Ids(which),
    };

    public static JsonObject RemoveInterferences(IEnumerable<Guid> objects, IEnumerable<Guid>? cutters) => new()
    {
        ["do"] = "remove_interferences",
        ["objects"] = Edits.Ids(objects),
        ["cutters"] = cutters is null ? null : Edits.Ids(cutters),
    };

    /// <summary>Put solids of objects in another place: their text in the frame of the object, and their volume.</summary>
    public static JsonObject Replace(IEnumerable<(Guid Object, Guid Solid, string Blob, double Volume)> items) => new()
    {
        ["do"] = "replace_solids",
        ["items"] = new JsonArray([.. items.Select(i => (JsonNode)new JsonObject
        {
            ["object"] = i.Object.ToString(), ["solid"] = i.Solid.ToString(), ["blob"] = i.Blob, ["volume"] = i.Volume,
        })]),
    };

    public static JsonObject RefreshCutter(Guid cutter, string blob, double volume) =>
        new() { ["do"] = "refresh_cutter", ["cutter"] = cutter.ToString(), ["solid"] = blob, ["volume"] = volume };

    public static JsonObject Measure(IEnumerable<(Guid Object, double Volume)> measured) => new()
    {
        ["do"] = "measure_solids",
        ["items"] = new JsonArray([.. measured.Select(m => (JsonNode)new JsonObject { ["object"] = m.Object.ToString(), ["volume"] = m.Volume })]),
    };
}
