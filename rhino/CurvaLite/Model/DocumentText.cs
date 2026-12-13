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
    /// Take back what an import did to the text. Rhino does not record for undo that an import takes over the texts of
    /// a file, so this is not recorded either.
    /// </summary>
    public void PutBack(string? text)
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
