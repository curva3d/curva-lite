using System.Text.Json.Nodes;
using CurvaLite.Core;

namespace CurvaLite;

/// <summary>Typing the values of own fields on objects.</summary>
internal static class FieldValues
{
    /// <summary>Give the field the typed value on every object, in one undo step. Answers why not, or null.</summary>
    /// <param name="model">The document.</param>
    /// <param name="ids">The objects.</param>
    /// <param name="name">The field.</param>
    /// <param name="text">What was typed, in the units of the file. Empty takes the value away.</param>
    public static string? Type(DocumentModel model, IEnumerable<Guid> ids, string name, string text)
    {
        JsonObject[] edits = [.. ids.Select(id => FieldEdits.TypeValue(id, name, text, model.Units.Scale))];
        try
        {
            model.EditAsAction("Change value of a field", edits);
            return null;
        }
        catch (CoreException e)
        {
            return e.Message;
        }
    }
}
