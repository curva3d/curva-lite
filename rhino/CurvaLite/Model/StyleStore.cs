using System.Text.Json;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The wall styles of a document. They are saved as a text of the document, so undo covers them. A document without
/// that text has the starting styles.
/// </summary>
internal sealed class StyleStore(RhinoDoc doc)
{
    private const string Section = "CurvaLite", Entry = "WallStyles";

    private string? saved = Text(doc);

    private static StyleList Starting { get; } =
        CoreSession.Defaults.GetProperty("wall_styles").Deserialize<StyleList>(CoreSession.Names)!;

    /// <summary>The styles that the core has.</summary>
    public IReadOnlyList<WallStyle> Styles { get; private set; } = Starting.Styles;

    /// <summary>Whether Rhino changed the text: by undo, or by taking it over from an imported file.</summary>
    public bool IsTouched => Text(doc) != saved;

    /// <summary>The styles of a document, also when Curva Lite has no model of it yet.</summary>
    public static IReadOnlyList<WallStyle> Of(RhinoDoc doc) => Models.Find(doc)?.Styles.Styles ?? Read(Text(doc)).Styles;

    /// <summary>Read the text in the document.</summary>
    public StyleList Read()
    {
        saved = Text(doc);
        return Read(saved);
    }

    /// <summary>Remember what the core says.</summary>
    public void Track(StyleList? styles) => Styles = styles?.Styles ?? Styles;

    /// <summary>Save changed styles in the document.</summary>
    public void Write(StyleList styles)
    {
        doc.Strings.SetString(Section, Entry, JsonSerializer.Serialize(styles, CoreSession.Names));
        saved = Text(doc);
        Track(styles);
    }

    /// <summary>
    /// Take back what an import did to the text: walls bring the styles they need themselves. Rhino does not record
    /// for undo that an import takes over the texts of a file, so this is not recorded either.
    /// </summary>
    public void PutBack()
    {
        if (!IsTouched)
        {
            return;
        }
        bool isRecording = doc.UndoRecordingEnabled;
        doc.UndoRecordingEnabled = false;
        try
        {
            if (saved is null)
            {
                doc.Strings.Delete(Section, Entry);
            }
            else
            {
                doc.Strings.SetString(Section, Entry, saved);
            }
        }
        finally
        {
            doc.UndoRecordingEnabled = isRecording;
        }
        saved = Text(doc);
    }

    private static string? Text(RhinoDoc doc) => doc.Strings.GetValue(Section, Entry) is { Length: > 0 } text ? text : null;

    private static StyleList Read(string? text)
    {
        try
        {
            return text is not null && JsonSerializer.Deserialize<StyleList>(text, CoreSession.Names) is { Styles: not null } list
                && Array.TrueForAll(list.Styles, s => s is { Name: not null, Layers: not null })
                ? list
                : Starting;
        }
        catch (JsonException)
        {
            // Damaged data. Walls have their style in their own record too.
            return Starting;
        }
    }
}