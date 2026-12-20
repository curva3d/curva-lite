using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>Which size of its style a column or beam has, as its settings show it. Without a name it is <c>Other</c>: a size of its own.</summary>
internal static class MemberSizes
{
    public const string Other = "Other";

    /// <summary>The settings with a size of its own, and what they are in a size of a style.</summary>
    private static readonly (string Key, Func<ProfileSize, double> Read)[] Own =
    [
        ("width", s => s.Width), ("depth", s => s.Depth), ("web_thickness", s => s.WebThickness),
        ("flange_thickness", s => s.FlangeThickness), ("wall_thickness", s => s.WallThickness),
    ];

    /// <summary>The core's profiles with the sizes that each uses. They are the same in every document.</summary>
    private static readonly Dictionary<ObjectKind, ProfileChoice[]> Kinds = [];

    /// <summary>The names of the sizes of all styles of this kind of object, and <c>Other</c>, which is nothing.</summary>
    public static (string Value, string Label)[] Names(RhinoDoc doc, ObjectKind kind) =>
        [.. Styles(doc, kind).SelectMany(s => s.AllSizes).Select(s => s.Name).Distinct().Select(n => (n, n)), ("", Other)];

    /// <summary>The size that these settings say: the one with their name, and else the first of their style. Null when the style is unknown.</summary>
    public static ProfileSize? Of(RhinoDoc doc, ObjectKind kind, JsonObject settings)
    {
        ProfileSize[]? all = StyleOf(doc, kind, settings)?.AllSizes;
        return all?.FirstOrDefault(s => s.Name == Text(settings, "profile")) ?? all?[0];
    }

    /// <summary>What this setting is in a size of a style, or null for a setting that is no size.</summary>
    public static double? Value(ProfileSize? size, string key) =>
        size is not null && Own.FirstOrDefault(o => o.Key == key).Read is { } read ? read(size) : null;

    /// <summary>Show the first size for one that is not placed yet, as it will get it.</summary>
    public static void Complete(RhinoDoc doc, ObjectKind kind, JsonObject settings)
    {
        if (!HasOwn(settings))
        {
            settings["profile"] ??= Of(doc, kind, settings)?.Name;
        }
    }

    /// <summary>
    /// Change a setting of one that is not placed yet. A named size takes away its own sizes, a typed size makes it
    /// <c>Other</c>, and another style starts with its first size. The core does the same with one that is placed.
    /// </summary>
    public static void Set(RhinoDoc doc, ObjectKind kind, JsonObject settings, string key, JsonNode? value)
    {
        ProfileSize? before = Of(doc, kind, settings);
        settings[key] = value;
        if (key == "profile" && value is not null)
        {
            Array.ForEach(Own, o => settings[o.Key] = null);
        }
        else if (key == "profile" && before is not null)
        {
            Array.ForEach(Own, o => settings[o.Key] ??= o.Read(before));
        }
        else if (key == "style" && !HasOwn(settings))
        {
            settings["profile"] = Of(doc, kind, settings)?.Name;
        }
        else if (Own.Any(o => o.Key == key))
        {
            settings["profile"] = HasOwn(settings) ? null : Of(doc, kind, settings)?.Name;
        }
    }

    /// <summary>Whether a setting says something about these objects. A rectangle has no web.</summary>
    public static bool IsUsed(RhinoDoc doc, ObjectKind kind, string key, IReadOnlyList<JsonObject> settings)
    {
        if (Own.All(o => o.Key != key))
        {
            return true;
        }
        if (!Kinds.TryGetValue(kind, out ProfileChoice[]? known))
        {
            Kinds[kind] = known = Models.For(doc).Core.Profiles(kind).Kinds;
        }
        return settings.Select(s => StyleOf(doc, kind, s)?.Profile.Kind)
            .Any(profile => known.FirstOrDefault(k => k.Key == profile)?.Sizes.Contains(key) ?? true);
    }

    private static bool HasOwn(JsonObject settings) => Own.Any(o => settings[o.Key] is not null);

    private static ProfileStyle? StyleOf(RhinoDoc doc, ObjectKind kind, JsonObject settings) =>
        Styles(doc, kind).FirstOrDefault(s => s.Name == Text(settings, "style"));

    private static IEnumerable<ProfileStyle> Styles(RhinoDoc doc, ObjectKind kind) => StyleStore.AllOf(doc, kind).OfType<ProfileStyle>();

    private static string? Text(JsonObject settings, string key) => settings[key]?.GetValue<string>();
}
