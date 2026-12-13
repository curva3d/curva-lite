using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;

namespace CurvaLite.UI;

/// <summary>
/// Changes to the wall styles that are only shown yet. The core says each time whether a change is possible, and the
/// preview shows the walls as they would become.
/// </summary>
internal sealed class StyleDraft(DocumentModel model, PreviewConduit preview)
{
    private readonly List<JsonObject> edits = [];

    /// <summary>The changes so far, to make them when the user agrees.</summary>
    public IReadOnlyList<JsonObject> Edits => edits;

    /// <summary>The styles with the changes.</summary>
    public IReadOnlyList<WallStyle> Styles { get; private set; } = model.Styles.Styles;

    /// <summary>Why the last change was refused, or null.</summary>
    public string? Error { get; private set; }

    /// <summary>Add a change, when it is possible.</summary>
    public bool Try(JsonObject edit)
    {
        preview.Show([.. edits, edit]);
        Error = preview.Error;
        if (Error is null)
        {
            edits.Add(edit);
            Styles = preview.Last?.Styles?.Styles ?? model.Styles.Styles;
        }
        else
        {
            preview.Show(edits);
        }
        model.Doc.Views.Redraw();
        return Error is null;
    }

    /// <summary>This name, with a number when a style has it already.</summary>
    public string FreeName(string name)
    {
        string free = name;
        for (int number = 2; Styles.Any(s => s.Name.Equals(free, StringComparison.OrdinalIgnoreCase)); number++)
        {
            free = $"{name} {number}";
        }
        return free;
    }
}