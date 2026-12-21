using System.Text.Json.Nodes;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The own fields of a document and their starting values. They have no shape, so they are a text of the document, as the
/// tables are: undo covers them, and a document without that text has none.
/// </summary>
internal sealed class FieldStore(RhinoDoc doc)
{
    private readonly DocumentText text = new(doc, "Fields");
    private string? saved = new DocumentText(doc, "Fields").Value;

    /// <summary>How the core names this list.</summary>
    public const string Name = "document_fields";

    /// <summary>Whether Rhino changed the text: by undo, or by taking it over from an imported file.</summary>
    public bool IsTouched => text.Value != saved;

    /// <summary>The text in the document as the core reads it: no fields when it has none or it is damaged.</summary>
    public JsonNode Read()
    {
        saved = text.Value;
        return Peek();
    }

    /// <summary>The same, without taking the text as seen: Rhino's changes of it still show.</summary>
    public JsonNode Peek()
    {
        try
        {
            if (text.Value is { } now && JsonNode.Parse(now) is JsonObject { } list)
            {
                return list;
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // Damaged data: the fields are gone, but the model is not.
        }
        return new JsonObject();
    }

    /// <summary>Save changed fields in the document. Without any, nothing changed.</summary>
    public void Write(JsonNode? fields)
    {
        if (fields is null)
        {
            return;
        }
        text.Write(fields.ToJsonString());
        saved = text.Value;
    }

    /// <summary>Take back what an import did to the text: the fields of another file are not ours.</summary>
    public void PutBack() => text.WriteUnrecorded(saved);
}
