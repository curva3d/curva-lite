using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;

namespace CurvaLite.UI;

/// <summary>
/// Changes to the styles of one kind of object that are only shown yet. The core says each time whether a change is
/// possible, and the preview shows the objects as they would become.
/// </summary>
internal sealed class StyleDraft(DocumentModel model, PreviewConduit preview, ObjectKind kind = ObjectKind.Wall)
{
    private readonly List<JsonObject> edits = [];

    private readonly List<(CarriedLayer[] Layers, CarriedMaterial[] Materials, string Text, JsonObject? Only)> carried = [];

    /// <summary>The document.</summary>
    public DocumentModel Model => model;

    /// <summary>Remember layers and materials that imported styles name, to make them when the changes are made.</summary>
    public void Carry(CarriedLayer[] layers, CarriedMaterial[] materials, string text = "{}", JsonObject? only = null) => carried.Add((layers, materials, text, only));

    /// <summary>Make what imported styles need, in the undo step of the changes.</summary>
    public void MakeCarried() => carried.ForEach(c =>
    {
        StyleCarry.Ensure(model.Doc, c.Layers, c.Materials);
        StyleBlocks.Ensure(model.Doc, c.Text, c.Only);
    });

    /// <summary>Whether one of the changes is about how objects look.</summary>
    private bool hasLooks;

    /// <summary>The document.</summary>
    public Rhino.RhinoDoc Doc => model.Doc;

    /// <summary>What the styles are for.</summary>
    public ObjectKind Kind => kind;

    /// <summary>The changes so far, to make them when the user agrees.</summary>
    public IReadOnlyList<JsonObject> Edits => edits;

    /// <summary>The styles with the changes.</summary>
    public IReadOnlyList<IStyle> Styles { get; private set; } = model.StylesOf(kind).Styles;

    /// <summary>The profiles and materials that a style of columns or beams can have.</summary>
    public ProfileChoices Profiles => model.Core.Profiles(kind);

    /// <summary>The steel sections by name that the styles of this kind can take their sizes from.</summary>
    public SteelSection[] Sections => model.Core.SteelSections(kind);

    /// <summary>What a window style can be made of.</summary>
    public WindowChoices Windows => model.Core.WindowChoices();

    /// <summary>Why the last change was refused, or null.</summary>
    public string? Error { get; private set; }

    /// <summary>Add a change, when it is possible.</summary>
    /// <param name="edit">The change.</param>
    /// <param name="looks">Whether it is about how objects look.</param>
    public bool Try(JsonObject edit, bool looks = false)
    {
        preview.Show([.. edits, edit], looks: looks || hasLooks);
        Error = preview.Error;
        if (Error is null)
        {
            edits.Add(edit);
            hasLooks |= looks;
            Styles = preview.Last?.StylesOf(kind)?.All ?? model.StylesOf(kind).Styles;
        }
        else
        {
            preview.Show(edits, looks: hasLooks);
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