using Rhino;
using Rhino.Display;
using Rhino.DocObjects;

namespace CurvaLite.Display;

/// <summary>The objects that never show in a floor plan with its cut on, because their plan visibility says so.</summary>
internal static class PlanHidden
{
    private static (DocumentModel? Model, int Revision) last;
    private static HashSet<Guid> hidden = [];

    /// <summary>Whether a view is such a floor plan, and leaves an object out.</summary>
    public static bool Hides(RhinoObject item, RhinoViewport view) =>
        item.Document is { } doc && Models.Find(doc) is { } model && In(model).Contains(item.Id) && LevelViews.IsPlan(view) && LevelViews.Cut(doc, view) is not null;

    /// <summary>Views ask this for every object in every frame, so the settings are only read again after a change.</summary>
    private static HashSet<Guid> In(DocumentModel model)
    {
        if (last != (model, model.Revision))
        {
            hidden = [.. model.Objects.Values.Where(o => o.Record.Settings()["plan_visibility"]?.GetValue<string>() == "hidden").Select(o => o.Record.Id)];
            last = (model, model.Revision);
        }
        return hidden;
    }
}
