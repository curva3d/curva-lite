using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The edits for arrays of doors, windows and openings. Distances are in metres.</summary>
internal static class HoleEdits
{
    /// <summary>Copy openings along their wall and upwards. The numbers count the ones that are there.</summary>
    public static JsonObject Array(IEnumerable<Guid> ids, IEnumerable<Guid> copies, int along, double alongDistance, int up, double upDistance) => new()
    {
        ["do"] = "array_openings",
        ["ids"] = Edits.Ids(ids),
        ["new_ids"] = Edits.Ids(copies),
        ["along"] = new JsonObject { ["count"] = along, ["distance"] = alongDistance },
        ["up"] = new JsonObject { ["count"] = up, ["distance"] = upDistance },
    };

}
