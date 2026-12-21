using System.Text.Json;
using Rhino;

namespace CurvaLite.Clashes;

/// <summary>
/// The clash tests of a document. They are saved with the file as a text, like the tables, so they open again
/// with it. Nothing is cached: each read takes what the document holds now.
/// </summary>
internal static class ClashTestStore
{
    private const string Entry = "ClashTests";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    /// <summary>The tests in the order the user made them. A damaged text gives none.</summary>
    public static IReadOnlyList<ClashTest> Load(RhinoDoc doc)
    {
        string? text = new DocumentText(doc, Entry).Value;
        if (text is null)
        {
            return [];
        }
        try
        {
            return JsonSerializer.Deserialize<List<ClashTest>>(text, Options) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Write the whole list. A change of a test is one undo step; a change of how it runs is not.</summary>
    public static void Save(RhinoDoc doc, IReadOnlyList<ClashTest> tests, string? undoName)
    {
        string text = JsonSerializer.Serialize(tests, Options);
        if (undoName is null)
        {
            new DocumentText(doc, Entry).Write(text);
            return;
        }
        uint record = doc.BeginUndoRecord(undoName);
        try
        {
            new DocumentText(doc, Entry).Write(text);
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
    }

    /// <summary>Put a changed test in place of the one with its id, or add it at the end when it is new.</summary>
    public static void Put(RhinoDoc doc, ClashTest test, string undoName)
    {
        List<ClashTest> tests = [.. Load(doc)];
        int index = tests.FindIndex(t => t.Id == test.Id);
        if (index < 0)
        {
            tests.Add(test);
        }
        else
        {
            tests[index] = test;
        }
        Save(doc, tests, undoName);
    }

    /// <summary>Take a test out of the document for good.</summary>
    public static void Delete(RhinoDoc doc, Guid id) => Save(doc, [.. Load(doc).Where(t => t.Id != id)], "Delete clash test");
}
