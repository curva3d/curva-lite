using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;

namespace CurvaLite.UI;

/// <summary>A field in a list, with the value that the list shows.</summary>
/// <param name="Line">The field.</param>
/// <param name="Value">What is typed in its place, or empty.</param>
/// <param name="IsHere">Whether the field is defined in this list. Else only its value is, as the fields of the file in a style.</param>
internal sealed record FieldRow(FieldLine Line, string Value, bool IsHere = true);

/// <summary>Where a list of fields is kept: the file, or a style. Each change answers null when it was done, else why not.</summary>
internal interface IFieldSource
{
    IReadOnlyList<FieldRow> Rows();

    IReadOnlyList<FieldKindInfo> Kinds { get; }

    IReadOnlyList<string> ObjectKinds { get; }

    IReadOnlyList<string> Layers { get; }

    string? Add(FieldDefinition field);

    string? Edit(string name, FieldDefinition field);

    string? Remove(string name);

    /// <summary>Give the field the value that was typed. Empty text takes it away.</summary>
    string? Type(string name, string text);

    /// <summary>How many objects lose a value when the field goes.</summary>
    int Uses(string name);

    /// <summary>How many styles lose a value when the field goes.</summary>
    int StyleUses(string name);
}

/// <summary>The fields of the file, which every object has that they are meant for.</summary>
internal sealed class DocumentFieldSource(DocumentModel model) : IFieldSource
{
    private FieldAnswer Answer => model.Core.Fields(null, "", model.Units.Scale);

    public IReadOnlyList<FieldKindInfo> Kinds => Answer.Kinds;

    public IReadOnlyList<string> ObjectKinds => Answer.Objects;

    public IReadOnlyList<string> Layers => [.. model.Doc.Layers.Where(l => !l.IsDeleted).Select(l => l.FullPath)];

    public IReadOnlyList<FieldRow> Rows() => [.. Answer.Document.Select(l => new FieldRow(l, FieldText.Show(l.Own)))];

    public string? Add(FieldDefinition field) => Run("Add field", FieldEdits.AddDocumentField(field));

    public string? Edit(string name, FieldDefinition field) => Run("Change field", FieldEdits.EditDocumentField(name, field));

    public string? Remove(string name) => Run("Remove field", FieldEdits.RemoveDocumentField(name));

    public string? Type(string name, string text) => Run("Change value of a field", FieldEdits.TypeDocumentValue(name, text, model.Units.Scale));

    public int Uses(string name) => Answer.Document.FirstOrDefault(l => l.Name == name)?.Uses ?? 0;

    public int StyleUses(string name) => Answer.Document.FirstOrDefault(l => l.Name == name)?.StyleUses ?? 0;

    private string? Run(string what, JsonObject edit)
    {
        try
        {
            model.EditAsAction(what, edit);
            return null;
        }
        catch (CoreException e)
        {
            return e.Message;
        }
    }
}

/// <summary>
/// The fields of one style. It has fields of its own, and a value for each field of the file that is meant for its kind of
/// object. Every object of the style shows those values, unless it has one of its own.
/// </summary>
internal sealed class StyleFieldSource(DocumentModel model, string kind, Func<IStyle?> current, Func<IStyle, IStyle, string?> change) : IFieldSource
{
    private FieldAnswer Answer => model.Core.Fields(null, "", model.Units.Scale);

    public IReadOnlyList<FieldKindInfo> Kinds => Answer.Kinds;

    public IReadOnlyList<string> ObjectKinds => Answer.Objects;

    public IReadOnlyList<string> Layers => [.. model.Doc.Layers.Where(l => !l.IsDeleted).Select(l => l.FullPath)];

    public IReadOnlyList<FieldRow> Rows()
    {
        if (current() is not { } style)
        {
            return [];
        }
        JsonObject fields = FieldText.FieldsOf(style);
        JsonObject values = fields["values"] as JsonObject ?? [];
        double unit = model.Units.Scale;
        FieldRow Row(FieldDefinition def, bool isHere, FieldLine? of = null)
        {
            JsonNode? value = FieldText.InFileUnits(values[def.Name], def.Kind, unit);
            FieldLine line = of ?? new FieldLine(def.Name, def.Category, def.Kind, def.Description, def.Objects, def.Layers, value, value);
            return new FieldRow(line with { Own = value, Shown = value }, FieldText.Show(value), isHere);
        }
        IEnumerable<FieldRow> own = FieldText.Definitions(fields).Select(d => Row(d, true));
        IEnumerable<FieldRow> document = Answer.Document
            .Where(l => l.Objects.Length == 0 || l.Objects.Contains(kind))
            .Where(l => !FieldText.Definitions(fields).Any(d => string.Equals(d.Name, l.Name, StringComparison.OrdinalIgnoreCase)))
            .Select(l => Row(l.Definition, false, l));
        return [.. own, .. document];
    }

    public string? Add(FieldDefinition field) => Change(fields =>
    {
        JsonArray defs = fields["defs"] as JsonArray ?? [];
        defs.Add(JsonSerializer.SerializeToNode(field, CoreSession.Names));
        fields["defs"] = defs;
    });

    public string? Edit(string name, FieldDefinition field) => Change(fields =>
    {
        JsonArray defs = fields["defs"] as JsonArray ?? [];
        int at = defs.ToList().FindIndex(d => string.Equals(d?["name"]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase));
        if (at >= 0)
        {
            defs[at] = JsonSerializer.SerializeToNode(field, CoreSession.Names);
        }
        if (fields["values"] is JsonObject values && values.Remove(name, out JsonNode? kept) && kept is not null)
        {
            values[field.Name] = kept;
        }
    });

    public string? Remove(string name) => Change(fields =>
    {
        JsonArray defs = fields["defs"] as JsonArray ?? [];
        foreach (JsonNode? d in defs.ToList().Where(d => string.Equals(d?["name"]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase)))
        {
            defs.Remove(d);
        }
        (fields["values"] as JsonObject)?.Remove(name);
    });

    public string? Type(string name, string text)
    {
        FieldRow? row = Rows().FirstOrDefault(r => r.Line.Name == name);
        if (row is null)
        {
            return $"There is no field named \"{name}\".";
        }
        try
        {
            JsonNode? value = model.Core.FieldValue(row.Line.Kind, text, model.Units.Scale);
            return Change(fields =>
            {
                JsonObject values = fields["values"] as JsonObject ?? [];
                values.Remove(name);
                if (value is not null)
                {
                    values[name] = value;
                }
                fields["values"] = values;
            });
        }
        catch (CoreException e)
        {
            return e.Message;
        }
    }

    /// <summary>A style does not count how many objects have a value of their own.</summary>
    public int Uses(string name) => 0;

    public int StyleUses(string name) => 0;

    private string? Change(Action<JsonObject> make)
    {
        if (current() is not { } style)
        {
            return "There is no style.";
        }
        JsonObject fields = FieldText.FieldsOf(style);
        make(fields);
        return change(style, FieldText.With(style, fields));
    }
}
