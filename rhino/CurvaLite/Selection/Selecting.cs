using CurvaLite.Commands;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace CurvaLite.Selection;

/// <summary>What the select commands share: which objects may be picked, selecting them and saying how many.</summary>
internal static class Selecting
{
    /// <summary>
    /// The objects of Curva Lite in the document that a command may select: not hidden, not locked (object or layer),
    /// and not inside a block.
    /// </summary>
    public static RhinoObject[] Candidates(RhinoDoc doc)
    {
        DocumentModel model = Models.For(doc);
        ObjectEnumeratorSettings settings = new()
        {
            NormalObjects = true,
            HiddenObjects = false,
            LockedObjects = false,
            ReferenceObjects = false,
            DeletedObjects = false,
        };
        return [.. doc.Objects.GetObjectList(settings)
            .Where(item => MayBeSelected(doc, item) && SelectionKind.Of(model, item) is not null)];
    }

    /// <summary>The objects of Curva Lite that the user has selected already.</summary>
    public static RhinoObject[] Selected(RhinoDoc doc)
    {
        DocumentModel model = Models.For(doc);
        return [.. doc.Objects.GetSelectedObjects(false, false).Where(item => SelectionKind.Of(model, item) is not null)];
    }

    /// <summary>Selects these objects and no others, and says how many there are.</summary>
    /// <returns>Success when something was selected, Nothing when there was nothing to select.</returns>
    public static Result Select(RhinoDoc doc, IEnumerable<RhinoObject> items, string singular, string plural)
    {
        RhinoObject[] found = [.. items];
        // As tried in VisualARQ 3.2, the new objects are added to those selected already.
        foreach (RhinoObject item in found)
        {
            doc.Objects.Select(item.Id, true);
        }
        doc.Views.Redraw();
        RhinoApp.WriteLine(found.Length switch
        {
            0 => $"There are no {plural} to select.",
            1 => $"1 {singular} selected.",
            _ => $"{found.Length} {plural} selected.",
        });
        return found.Length > 0 ? Result.Success : Result.Nothing;
    }

    /// <summary>Selects every object of one kind in the document.</summary>
    public static Result OfKind(RhinoDoc doc, SelectionKind kind)
    {
        DocumentModel model = Models.For(doc);
        return Select(doc, Candidates(doc).Where(item => kind.Is(model, item)), kind.Singular, kind.Plural);
    }

    /// <summary>
    /// Selects the objects of the kind, or of the kind and style, of the objects picked. The objects selected already
    /// are the ones picked; when nothing is selected, the user picks one.
    /// </summary>
    public static Result Like(RhinoDoc doc, bool sameStyle)
    {
        DocumentModel model = Models.For(doc);
        RhinoObject[] chosen = Selected(doc);
        if (chosen.Length == 0)
        {
            // As tried in VisualARQ 3.2: objects, one after the other until Enter. What is picked stays selected.
            using Rhino.Input.Custom.GetObject get = new() { SubObjectSelect = false };
            get.SetCommandPrompt("Select objects");
            get.SetCustomGeometryFilter((item, _, _) => SelectionKind.Of(model, item) is not null);
            get.EnableUnselectObjectsOnExit(false);
            if (get.GetMultiple(1, 0) != Rhino.Input.GetResult.Object)
            {
                return Result.Cancel;
            }
            chosen = [.. get.Objects().Select(o => o.Object()).OfType<RhinoObject>()];
        }
        // Each object of the model says its style; a kind without one, such as a door, has none.
        (SelectionKind Kind, string? Style)[] wanted = [.. chosen.Select(item => (
            Kind: SelectionKind.Of(model, item)!,
            Style: Ours.Of(model, item)?.Style))];
        bool Matches(RhinoObject item) => wanted.Any(w => w.Kind.Is(model, item)
            && (!sameStyle || Ours.Of(model, item)?.Style == w.Style));
        return Select(doc, Candidates(doc).Where(Matches), "object", "objects");
    }

    private static bool MayBeSelected(RhinoDoc doc, RhinoObject item)
    {
        if (item is { IsReference: true } or { IsDeleted: true } or { IsHidden: true } or { IsLocked: true }
            || item.Attributes.IsInstanceDefinitionObject)
        {
            return false;
        }
        Rhino.DocObjects.Layer layer = doc.Layers[item.Attributes.LayerIndex];
        return layer.IsVisible && !layer.IsLocked;
    }
}
