using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>Which list of styles.</summary>
internal enum StylesOf
{
    /// <summary>Section lines.</summary>
    Section,

    /// <summary>Plan drawings.</summary>
    Plan,

    /// <summary>Section drawings.</summary>
    SectionView,
}

/// <summary>
/// The lists of styles of section lines, plan drawings and section drawings. Each is a text of the document, like the levels,
/// so undo and saving cover it. A file without the text has the starting list. Objects keep a whole copy of their style.
/// </summary>
internal static class StyleLists
{
    /// <summary>The name of the list in the core and on the command line.</summary>
    public static string Key(this StylesOf of) => of switch
    {
        StylesOf.Section => "section",
        StylesOf.Plan => "plan",
        _ => "section_view",
    };

    /// <summary>What the user calls them.</summary>
    public static string Words(this StylesOf of) => of switch
    {
        StylesOf.Section => "Section line",
        StylesOf.Plan => "Plan view",
        _ => "Section view",
    };

    /// <summary>The list as the core has it after a change, without writing it.</summary>
    /// <exception cref="CoreException">The change is not possible.</exception>
    public static JsonObject After(RhinoDoc doc, StylesOf of, JsonObject? edit) => Call(of, Saved(doc, of), edit);

    /// <summary>The styles of a list, whole, in the order of the list.</summary>
    public static JsonObject[] All(RhinoDoc doc, StylesOf of, JsonObject? list = null) =>
        [.. (list ?? After(doc, of, null))["styles"]!.AsArray().Select(s => s!.AsObject())];

    /// <summary>The style with this name, whole, or the first one.</summary>
    public static JsonObject Find(RhinoDoc doc, StylesOf of, string? name)
    {
        JsonObject[] all = All(doc, of);
        // A copy, because a node can have only one parent.
        return (JsonObject)(all.FirstOrDefault(s => string.Equals(s["name"]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase)) ?? all[0]).DeepClone();
    }

    /// <summary>Whether the style is still the one that every file starts with, so that it changes nothing about a drawing.</summary>
    public static bool IsStarting(StylesOf of, JsonObject style) =>
        JsonNode.DeepEquals(style, Call(of, null, null)["styles"]!.AsArray()[0]);

    /// <summary>The names of the styles.</summary>
    public static string[] Names(RhinoDoc doc, StylesOf of) => [.. All(doc, of).Select(s => s["name"]!.GetValue<string>())];

    /// <summary>Write a list in the open undo step.</summary>
    public static void Write(RhinoDoc doc, StylesOf of, JsonObject list)
    {
        new DocumentText(doc, Entry(of)).Write(list.ToJsonString());
        doc.Modified = true;
    }

    /// <summary>The names of styles that objects still have.</summary>
    public static string[] Used(RhinoDoc doc, StylesOf of)
    {
        if (of == StylesOf.Section)
        {
            return [.. Models.For(doc).Objects.Values.Where(o => o.Kind == ObjectKind.Section)
                .Select(o => StyleName(o.Record.Text)).OfType<string>().Distinct()];
        }
        string kind = of == StylesOf.Plan ? "plan" : "section";
        return [.. Drawings.DrawingMaker.All(doc).Where(d => d.Record.Kind == kind)
            .Select(d => d.Record.Settings()["drawing_style"]?["name"]?.GetValue<string>()).OfType<string>().Distinct()];
    }

    /// <summary>The name of the style in a record of the core.</summary>
    private static string? StyleName(string record) =>
        JsonNode.Parse(record)?["style"]?["name"]?.GetValue<string>();

    private static string Entry(StylesOf of) => $"Styles {of.Key()}";

    private static JsonNode? Saved(RhinoDoc doc, StylesOf of)
    {
        try
        {
            return new DocumentText(doc, Entry(of)).Value is { } text ? JsonNode.Parse(text) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonObject Call(StylesOf of, JsonNode? saved, JsonObject? edit) =>
        JsonNode.Parse(NativeCore.Call(new JsonObject
        {
            ["do"] = "drawing_styles",
            ["of"] = of.Key(),
            ["saved"] = saved,
            ["edit"] = edit?.DeepClone(),
        }).GetRawText())!.AsObject();
}
