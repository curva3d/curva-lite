using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The edits of the kind of joint where walls meet (docs/behaviour/26-curved-walls.md). Each wall holds the choices of its corners.</summary>
internal static class JointEdits
{
    /// <summary>The kinds, as the core names them.</summary>
    public static readonly string[] Kinds = ["automatic", "none", "mitre", "butt"];

    /// <summary>
    /// Sets the kind and the sort order of the joint of these walls. Every wall keeps its other joints. The starting choice, automatic with
    /// order 1, takes the choice away.
    /// </summary>
    public static JsonObject[] Choose(DocumentModel model, IReadOnlyList<Guid> ids, string kind, int order)
    {
        HashSet<Guid> corner = [.. ids];
        List<JsonObject> edits = [];
        foreach (Guid id in corner)
        {
            JsonArray kept = [];
            if (model.Get(id)?.Record.Settings()["joints"] is JsonArray held)
            {
                foreach (JsonNode? choice in held)
                {
                    HashSet<Guid> walls = [.. (choice?["walls"] as JsonArray ?? []).Select(w => Guid.Parse(w!.GetValue<string>()))];
                    if (!walls.SetEquals(corner) && choice is not null)
                    {
                        kept.Add(choice.DeepClone());
                    }
                }
            }
            if (kind != "automatic" || order != 1)
            {
                kept.Add(new JsonObject
                {
                    ["walls"] = Edits.Ids(corner),
                    ["kind"] = kind,
                    ["order"] = order,
                });
            }
            edits.Add(Edits.Change(ObjectKind.Wall, [id], "joints", kept));
        }
        return [.. edits];
    }
}
