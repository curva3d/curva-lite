using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The buttons of a styles window that take styles from a file and write them to one, for the kind of the window.</summary>
internal static class StylesCarrying
{
    /// <summary>Take styles of this kind from a file into the draft. The layers and materials they name are made when the window is accepted.</summary>
    /// <returns>What to tell the user, or null when the user cancelled.</returns>
    public static string? Import(RhinoDoc doc, StyleDraft draft, string? path = null, JsonObject? only = null)
    {
        string key = draft.Kind.Key();
        if (path is null)
        {
            OpenFileDialog dialog = new() { Title = "Import styles", Filter = "Styles (*.json;*.3dm)|*.json;*.3dm" };
            if (!dialog.ShowOpenDialog())
            {
                return null;
            }
            path = dialog.FileName;
        }
        try
        {
            string text = StyleFiles.Read(path);
            StylesPlan plan = draft.Model.Core.StylesPlan(text, null).Plan;
            if (only is null)
            {
                using StylesChooser chooser = new("Styles to take", plan.Contents, key);
                chooser.UseRhinoStyle();
                if (!chooser.ShowModal() || chooser.Chosen() is not { } chosen)
                {
                    return null;
                }
                only = chosen;
            }
            JsonObject kindOnly = new() { ["styles"] = new JsonObject { [key] = only["styles"]?[key]?.DeepClone() ?? new JsonArray() } };
            StylesPlan done = draft.Model.Core.StylesPlan(text, kindOnly).Plan;
            if (!draft.Try(CoreSession.ImportStyles(text, kindOnly)))
            {
                return draft.Error;
            }
            draft.Carry(done.Layers, done.Materials, text, kindOnly);
            ImportedStyles? kind = done.Kinds.GetValueOrDefault(key);
            return kind is null ? "The file has no styles of this kind." :
                $"{kind.Added.Length + kind.Renamed.Length} added, {kind.Same.Length} were in the model already"
                + (kind.Renamed.Length > 0 ? $"; {string.Join(", ", kind.Renamed.Select(r => $"{r[0]} is now {r[1]}"))}." : ".");
        }
        catch (CoreException e)
        {
            return e.Message;
        }
    }

    /// <summary>Write the styles of this kind, as they are in the document, to a file.</summary>
    public static string? Export(StyleDraft draft, string? path = null)
    {
        if (path is null)
        {
            SaveFileDialog dialog = new() { Title = "Export styles", Filter = "Curva Lite styles (*.json)|*.json", FileName = $"{draft.Kind.Words()} styles.json" };
            if (!dialog.ShowSaveDialog())
            {
                return null;
            }
            path = dialog.FileName;
        }
        try
        {
            return StyleFiles.Export(draft.Model, path, new JsonObject { ["kinds"] = new JsonArray(draft.Kind.Key()) });
        }
        catch (CoreException e)
        {
            return e.Message;
        }
    }
}
