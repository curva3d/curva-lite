using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The buildings and levels of the open documents. They are saved as a text of the document, written with the first
/// change, so undo covers them and a file without that text stays as it is.
/// </summary>
internal static class LevelStore
{
    /// <summary>What was read from a text: the levels, or why they cannot be used.</summary>
    private sealed record Known(string? Text, FileLevels? Levels, string? Error);

    private static readonly Dictionary<uint, Known> Read = [];
    private static readonly Dictionary<uint, Known> Seen = [];
    private static readonly Dictionary<uint, string?> Importing = [];

    /// <summary>The levels of a document.</summary>
    /// <exception cref="CoreException">A newer version of Curva Lite made them.</exception>
    public static FileLevels Of(RhinoDoc doc)
    {
        Known known = Look(doc);
        return known.Levels ?? throw new CoreException(known.Error ?? "");
    }

    /// <summary>The same, or null when they cannot be used.</summary>
    public static FileLevels? Find(RhinoDoc doc) => Look(doc).Levels;

    /// <summary>Change the list as one undo step.</summary>
    /// <exception cref="CoreException">The change is not possible. Nothing has changed.</exception>
    public static void Edit(RhinoDoc doc, JsonObject edit)
    {
        FileLevels before = Of(doc);
        FileLevels after = CoreSession.Levels(Edits.Json(before.List), edit);
        string text = JsonSerializer.Serialize(after.List, CoreSession.Names);
        if (text == JsonSerializer.Serialize(before.List, CoreSession.Names))
        {
            return;
        }
        uint record = doc.BeginUndoRecord("Levels");
        try
        {
            In(doc).Write(text);
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
        doc.Modified = true;
        Update(doc);
    }

    /// <summary>Let the views follow when the list changed, also by undo.</summary>
    public static void Update(RhinoDoc? doc)
    {
        if (doc is null)
        {
            return;
        }
        Known now = Look(doc);
        Known? before = Seen.GetValueOrDefault(doc.RuntimeSerialNumber);
        Seen[doc.RuntimeSerialNumber] = now;
        if (before is not null && now != before)
        {
            if (before.Levels is not null && now.Levels is not null)
            {
                LevelViews.Follow(doc, before.Levels, now.Levels);
            }
            doc.Views.Redraw();
        }
    }

    public static void Forget(RhinoDoc doc)
    {
        Read.Remove(doc.RuntimeSerialNumber);
        Seen.Remove(doc.RuntimeSerialNumber);
    }

    /// <summary>
    /// Remember the list before an import. Rhino takes over the texts of the other file where this one has none, but
    /// its levels are not of this file.
    /// </summary>
    public static void BeforeImport(RhinoDoc doc) => Importing[doc.RuntimeSerialNumber] = In(doc).Value;

    public static void AfterImport(RhinoDoc doc)
    {
        if (Importing.Remove(doc.RuntimeSerialNumber, out string? text))
        {
            In(doc).PutBack(text);
        }
    }

    private static DocumentText In(RhinoDoc doc) => new(doc, "Levels");

    /// <summary>Views ask for this each time they are drawn, so a text is only read once.</summary>
    private static Known Look(RhinoDoc doc)
    {
        string? text = In(doc).Value;
        if (!Read.TryGetValue(doc.RuntimeSerialNumber, out Known? known) || known.Text != text)
        {
            Read[doc.RuntimeSerialNumber] = known = Parse(text);
        }
        return known;
    }

    private static Known Parse(string? text)
    {
        try
        {
            return new Known(text, CoreSession.Levels(Json(text), null), null);
        }
        catch (CoreException e)
        {
            return new Known(text, null, e.Message);
        }
    }

    /// <summary>The text as data. Damaged text is like none: the core then gives the list of a new file.</summary>
    private static JsonNode? Json(string? text)
    {
        try
        {
            return text is null ? null : JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
