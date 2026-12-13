using Rhino;

namespace CurvaLite;

/// <summary>A text that Curva Lite saves in a document. Rhino undoes and saves it with the document.</summary>
internal readonly record struct DocumentText(RhinoDoc Doc, string Entry)
{
    private const string Section = "CurvaLite";

    /// <summary>The text, or null when the document has none.</summary>
    public string? Value => Doc.Strings.GetValue(Section, Entry) is { Length: > 0 } text ? text : null;

    public void Write(string text) => Doc.Strings.SetString(Section, Entry, text);

    /// <summary>
    /// Write what follows from something that Rhino does not record for undo itself: an import that takes over the texts
    /// of a file, and another unit. Null takes the text away.
    /// </summary>
    public void WriteUnrecorded(string? text)
    {
        if (Value == text)
        {
            return;
        }
        bool isRecording = Doc.UndoRecordingEnabled;
        Doc.UndoRecordingEnabled = false;
        try
        {
            if (text is null)
            {
                Doc.Strings.Delete(Section, Entry);
            }
            else
            {
                Write(text);
            }
        }
        finally
        {
            Doc.UndoRecordingEnabled = isRecording;
        }
    }
}
