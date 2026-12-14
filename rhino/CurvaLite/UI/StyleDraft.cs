using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;

namespace CurvaLite.UI;

/// <summary>
/// Changes to the wall styles or the slab styles that are only shown yet. The core says each time whether a change is
/// possible, and the preview shows the objects as they would become.
/// </summary>
internal sealed class StyleDraft(DocumentModel model, PreviewConduit preview, ObjectKind kind = ObjectKind.Wall)
{
    private readonly List<JsonObject> edits = [];

    /// <summary>What the styles are for.</summary>
    public ObjectKind Kind => kind;

    /// <summary>The changes so far, to make them when the user agrees.</summary>
    public IReadOnlyList<JsonObject> Edits => edits;

    /// <summary>The styles with the changes.</summary>
    public IReadOnlyList<LayerStyle> Styles { get; private set; } = model.StylesOf(kind).Styles;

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
            StyleList? changed = kind == ObjectKind.Slab ? preview.Last?.SlabStyles : preview.Last?.Styles;
            Styles = changed?.Styles ?? model.StylesOf(kind).Styles;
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