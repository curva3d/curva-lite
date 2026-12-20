using System.Text.Json.Nodes;
using CurvaLite.UI;
using Rhino;

namespace CurvaLite;

/// <summary>The settings of each kind of object as the user left them, for the next one, but for the elevation. They last until the document closes.</summary>
internal sealed class LastSettings(RhinoDoc doc)
{
    private readonly Dictionary<ObjectKind, JsonObject> kept = [];

    /// <summary>The settings for the next object.</summary>
    public JsonObject For(ObjectKind kind)
    {
        JsonObject starting = SettingField.Starting(kind);
        if (!kept.TryGetValue(kind, out JsonObject? last))
        {
            return starting;
        }
        JsonObject next = last.DeepClone().AsObject();
        // Undo or the styles window can have taken the style away.
        if (StyleStore.Kinds.Contains(kind) && !StyleStore.AllOf(doc, kind).Any(s => s.Name == next["style"]?.GetValue<string>()))
        {
            next["style"] = starting["style"]?.DeepClone();
        }
        return next;
    }

    public void Keep(ObjectKind kind, JsonObject settings)
    {
        // The ends and the reference of a section line are asked for each one.
        if (kind != ObjectKind.Section)
        {
            JsonObject last = settings.DeepClone().AsObject();
            // The next command starts at its own construction plane or level. An elevation that stays puts a slab
            // at a height that nobody expects.
            if (SettingField.Starting(kind)["elevation"] is { } elevation)
            {
                last["elevation"] = elevation.DeepClone();
            }
            kept[kind] = last;
        }
    }
}
