using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>
/// The list of parts of a railing style, as the core saves it: each part keeps every field it was read with. A style without
/// a list of its own shows the parts its fixed values give, as the core does, and keeps them when it is first changed.
/// </summary>
internal static class RailingPartList
{
    /// <summary>The kinds of part that the core knows, in the order the list offers them.</summary>
    public static readonly string[] Kinds = ["rail", "post", "baluster", "bar", "glass", "mesh"];

    /// <summary>The name of a kind as the user sees it.</summary>
    public static string Label(string kind) => kind switch
    {
        "rail" => "Rail",
        "post" => "Post",
        "baluster" => "Baluster",
        "bar" => "Horizontal bar",
        "glass" => "Glass",
        "mesh" => "Mesh",
        _ => kind,
    };

    /// <summary>The parts of the style: its own list when it has one, otherwise the parts of its fixed values.</summary>
    public static JsonArray Of(RailingStyle style)
    {
        if (style.Parts is { Count: > 0 } own)
        {
            return (JsonArray)own.DeepClone();
        }
        JsonArray list = [];
        if (style.TopRail is { } rail)
        {
            list.Add(PartOf("rail", rail, 0));
        }
        list.Add(PartOf("post", style.PostSize, style.PostSpacing));
        if (style.Infill is RailingStyle.Balusters or RailingStyle.Bars)
        {
            list.Add(PartOf(style.Infill == RailingStyle.Balusters ? "baluster" : "bar", style.InfillDiameter, style.ClearGap));
        }
        else if (style.Infill is RailingStyle.Glass or RailingStyle.Mesh)
        {
            list.Add(PartOf(style.Infill == RailingStyle.Glass ? "glass" : "mesh", style.PanelThickness, 0));
        }
        return list;
    }

    /// <summary>A part of the kind with this size and spacing, and nothing else of its own.</summary>
    public static JsonObject PartOf(string kind, double size, double spacing) => new()
    {
        ["kind"] = kind,
        ["size"] = size,
        ["spacing"] = spacing,
    };

    /// <summary>The size and spacing that a new part of the kind starts with, from the style's fixed values, as the core's own parts do.</summary>
    public static (double Size, double Spacing) Defaults(RailingStyle style, string kind) => kind switch
    {
        "rail" => (style.TopRail ?? 0.05, 0),
        "post" => (style.PostSize, style.PostSpacing),
        "glass" or "mesh" => (style.PanelThickness, 0),
        _ => (style.InfillDiameter, style.ClearGap),
    };

    /// <summary>The kind of a part, as read.</summary>
    public static string KindOf(JsonNode? part) => part?["kind"]?.GetValue<string>() ?? "";

    /// <summary>The name of a part in the list: its label and its number among the parts of its kind, so that each is told apart.</summary>
    public static string[] Titles(JsonArray parts)
    {
        Dictionary<string, int> seen = [];
        return [.. parts.Select(p =>
        {
            string kind = KindOf(p);
            seen[kind] = seen.GetValueOrDefault(kind) + 1;
            string name = p?["name"]?.GetValue<string>() is { Length: > 0 } own ? own : $"{Label(kind)} {seen[kind]}";
            return name;
        })];
    }

    /// <summary>The list with a part of the kind added at its end. Returns the new list.</summary>
    public static JsonArray Added(JsonArray parts, string kind, double size, double spacing)
    {
        JsonArray copy = (JsonArray)parts.DeepClone();
        copy.Add(PartOf(kind, size, spacing));
        return copy;
    }

    /// <summary>The list without the part with this number. A list keeps at least one part, since an empty one would read as the fixed values again.</summary>
    public static JsonArray Removed(JsonArray parts, int index)
    {
        if (index < 0 || index >= parts.Count || parts.Count == 1)
        {
            return (JsonArray)parts.DeepClone();
        }
        JsonArray copy = (JsonArray)parts.DeepClone();
        copy.RemoveAt(index);
        return copy;
    }

    /// <summary>The list with the part with this number moved one place up or down. A part at the end does not move that way.</summary>
    public static JsonArray Moved(JsonArray parts, int index, bool up)
    {
        int to = up ? index - 1 : index + 1;
        JsonArray copy = (JsonArray)parts.DeepClone();
        if (index < 0 || index >= copy.Count || to < 0 || to >= copy.Count)
        {
            return copy;
        }
        (JsonNode? first, JsonNode? second) = (copy[index]!.DeepClone(), copy[to]!.DeepClone());
        copy[index] = second;
        copy[to] = first;
        return copy;
    }

    /// <summary>Whether a part can move one place in the given direction.</summary>
    public static bool CanMove(JsonArray parts, int index, bool up) =>
        index >= 0 && index < parts.Count && (up ? index > 0 : index < parts.Count - 1);
}
