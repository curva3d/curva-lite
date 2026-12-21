using System.Text.Json.Nodes;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>Asking which styles to write or take: in a window, or on the command line for a command with a hyphen.</summary>
internal static class StylesChoice
{
    /// <summary>The styles that the user chose.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="title">What it is for.</param>
    /// <param name="contents">What there is to choose from, by the core's name of the kind.</param>
    /// <param name="mode">How the command runs.</param>
    /// <param name="only">The only kind, as the core names it, or null.</param>
    /// <returns>The selection for the core, or null when the user cancelled or nothing is left to choose.</returns>
    public static JsonObject? Ask(RhinoDoc doc, string title, Dictionary<string, string[]> contents, RunMode mode, string? only)
    {
        if (!contents.Any(c => c.Value.Length > 0 && (only is null || only == c.Key)))
        {
            RhinoApp.WriteLine("There are no styles to choose from.");
            return null;
        }
        if (mode == RunMode.Interactive)
        {
            using StylesChooser chooser = new(title, contents, only);
            chooser.UseRhinoStyle();
            return chooser.ShowModal(Rhino.UI.RhinoEtoApp.MainWindowForDocument(doc)) ? chooser.Chosen() : null;
        }
        return OnCommandLine(contents, only);
    }

    private static JsonObject? OnCommandLine(Dictionary<string, string[]> contents, string? only)
    {
        string[] keys = [.. StyleStore.Kinds.Select(k => k.Key()).Where(k => contents.TryGetValue(k, out string[]? n) && n.Length > 0)];
        string[] kinds = only is null ? keys : [only];
        if (only is null)
        {
            using GetString kind = new();
            kind.SetCommandPrompt($"Kind of styles: All, {string.Join(", ", keys.Select(k => StyleFiles.KindOf(k)!.Value.Words()))}. Press Enter for all");
            kind.AcceptNothing(true);
            GetResult got = kind.GetLiteralString();
            if (got == GetResult.String && !SettingField.Means(kind.StringResult().Trim(), "All"))
            {
                string typed = kind.StringResult().Trim();
                string? found = keys.FirstOrDefault(k => SettingField.Means(typed, StyleFiles.KindOf(k)!.Value.Words()) || SettingField.Means(typed, k));
                if (found is null)
                {
                    RhinoApp.WriteLine($"There are no styles of kind “{typed}”.");
                    return null;
                }
                kinds = [found];
            }
            else if (got is not (GetResult.String or GetResult.Nothing))
            {
                return null;
            }
        }
        string[]? names = null;
        if (kinds.Length == 1)
        {
            using GetString styles = new();
            styles.SetCommandPrompt("Names of the styles, separated by ;. Press Enter for all");
            styles.AcceptNothing(true);
            GetResult got = styles.GetLiteralString();
            if (got == GetResult.String && styles.StringResult().Trim().Length > 0)
            {
                names = [.. styles.StringResult().Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(
                    n => contents[kinds[0]].FirstOrDefault(c => SettingField.Means(n, c)) ?? n)];
            }
            else if (got is not (GetResult.String or GetResult.Nothing))
            {
                return null;
            }
        }
        JsonObject styleLists = [];
        foreach (string kind in kinds)
        {
            styleLists[kind] = new JsonArray([.. (names ?? contents[kind]).Select(n => JsonValue.Create(n))]);
        }
        return new JsonObject { ["styles"] = styleLists };
    }
}
