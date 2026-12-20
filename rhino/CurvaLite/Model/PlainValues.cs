using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>
/// The own values of plain Rhino objects, which Curva Lite does not hold: points, curves, surfaces, solids, meshes and
/// blocks. They are a user string of the object, so Rhino keeps them through save, copy and undo. Only the fields of the file
/// that fit "rhino object" show on them.
/// </summary>
internal static class PlainValues
{
    private const string Key = "CurvaLiteFieldValues";

    /// <summary>The values of an object, by field name, in metres and so on. Empty when it has none or the text is damaged.</summary>
    public static JsonObject Read(RhinoObject item)
    {
        try
        {
            if (item.Attributes.GetUserString(Key) is { Length: > 0 } text && JsonNode.Parse(text) is JsonObject values)
            {
                return values;
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // Damaged data: the object has no values.
        }
        return [];
    }

    /// <summary>The fields that fit the object, with the values it shows, in the units of the file.</summary>
    public static FieldLine[] Lines(DocumentModel model, RhinoObject item)
    {
        string layer = model.Doc.Layers.FindIndex(item.Attributes.LayerIndex)?.FullPath ?? "";
        return model.Core.PlainFields(Read(item), layer, model.Units.Scale);
    }

    /// <summary>Give the field the typed value on every object, in one undo step. Answers why not, or null.</summary>
    public static string? Type(DocumentModel model, IEnumerable<RhinoObject> items, string name, string text)
    {
        List<(RhinoObject Item, JsonObject Values)> changes = [];
        try
        {
            foreach (RhinoObject item in items)
            {
                FieldLine? line = Lines(model, item).FirstOrDefault(l => l.Name == name);
                if (line is null)
                {
                    continue;
                }
                JsonObject values = Read(item);
                if (model.Core.FieldValue(line.Kind, text, model.Units.Scale) is { } value)
                {
                    values[line.Name] = value.DeepClone();
                }
                else
                {
                    values.Remove(line.Name);
                }
                changes.Add((item, values));
            }
        }
        catch (CoreException e)
        {
            return e.Message;
        }
        uint record = model.Doc.BeginUndoRecord("Change value of a field");
        try
        {
            foreach ((RhinoObject item, JsonObject values) in changes)
            {
                using ObjectAttributes attributes = item.Attributes.Duplicate();
                if (values.Count == 0)
                {
                    attributes.DeleteUserString(Key);
                }
                else
                {
                    attributes.SetUserString(Key, values.ToJsonString());
                }
                model.Doc.Objects.ModifyAttributes(item, attributes, true);
            }
        }
        finally
        {
            model.Doc.EndUndoRecord(record);
        }
        return null;
    }
}
