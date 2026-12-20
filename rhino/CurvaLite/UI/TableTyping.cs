using System.Text.Json.Nodes;
using CurvaLite.Core;

namespace CurvaLite.UI;

/// <summary>What typing in a row of a table changes: one setting of all objects of the row.</summary>
internal static class TableTyping
{
    /// <summary>Settings that are lengths. Every other one that a row can change is a text.</summary>
    private static readonly string[] Lengths = ["height", "width", "elevation"];

    /// <summary>The edits for a typed value.</summary>
    /// <exception cref="CoreException">The value is no length where one is needed.</exception>
    public static JsonObject[] Edits(DocumentModel model, IEnumerable<Guid> ids, string key, string typed)
    {
        if (FieldEdits.NameOf(key) is { } field)
        {
            return [.. ids.Select(id => FieldEdits.TypeValue(id, field, typed, model.Units.Scale))];
        }
        JsonNode? value = typed.Trim();
        if (Lengths.Contains(key))
        {
            value = typed.Trim().Length == 0 ? null
                : SettingField.ReadLength(typed, model.Doc, out double metres) ? metres
                : throw new CoreException($"“{typed}” is no length.");
        }
        // Doors, openings and windows share one edit, and so do columns and beams.
        return [.. ids.Select(model.Get).OfType<Tracked>().GroupBy(t => t.Kind switch
            {
                ObjectKind.Opening or ObjectKind.Window => ObjectKind.Door,
                ObjectKind.Beam => ObjectKind.Column,
                _ => t.Kind,
            })
            .Select(g => Core.Edits.Change(g.Key, g.Select(t => t.Record.Id), key, value))];
    }
}
