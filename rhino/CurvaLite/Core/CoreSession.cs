using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>One open model in the core. All values are in metres and degrees.</summary>
internal sealed class CoreSession : IDisposable
{
    private static readonly JsonSerializerOptions Names = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private static readonly Lazy<JsonElement> StartingValues =
        new(() => NativeCore.Call(new JsonObject { ["do"] = "defaults" }));

    private readonly long session = NativeCore.Call(new JsonObject
    {
        ["do"] = "open",
        ["objects"] = Path.Combine(NativeCore.Folder, "opo"),
    }).GetInt64();

    /// <summary>The starting settings of walls and doors, and the values of the wall style.</summary>
    public static JsonElement Defaults => StartingValues.Value;

    public Changes Apply(IEnumerable<JsonObject> edits) => Read<Changes>("apply", ("edits", List(edits)));

    public Preview Preview(IEnumerable<JsonObject> edits) => Read<Preview>("preview", ("edits", List(edits)));

    public Changes Load(IEnumerable<string> walls, IEnumerable<string> doors) =>
        Read<Changes>("load", ("walls", Edits.Records(walls)), ("doors", Edits.Records(doors)));

    /// <summary>Objects with their full shapes, as if they were new.</summary>
    public Changes Shapes(IEnumerable<Guid> ids) => Read<Changes>("shapes", ("ids", Edits.Ids(ids)));

    public Snap? FindWall(double[] point, JsonObject settings) =>
        Read<Snap?>("find_wall", ("point", Edits.Numbers(point)), ("settings", settings.DeepClone()));

    public void Dispose() => NativeCore.Call(new JsonObject { ["do"] = "close", ["session"] = session });

    private static JsonArray List(IEnumerable<JsonObject> edits) => new([.. edits.Select(e => e.DeepClone())]);

    private T Read<T>(string what, params (string Name, JsonNode Value)[] fields)
    {
        JsonObject request = new() { ["do"] = what, ["session"] = session };
        foreach ((string name, JsonNode value) in fields)
        {
            request[name] = value;
        }
        return NativeCore.Call(request).Deserialize<T>(Names)!;
    }
}