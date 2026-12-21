using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino.FileIO;

namespace CurvaLite;

/// <summary>Writing styles to a file and taking them from one, as docs/behaviour/41-small-commands.md section 9 says.</summary>
internal static class StyleFiles
{
    private const string Section = "CurvaLite";

    /// <summary>The kinds of styles by the core's name.</summary>
    public static ObjectKind? KindOf(string key) => StyleStore.Kinds.Cast<ObjectKind?>().FirstOrDefault(k => k!.Value.Key() == key);

    /// <summary>The text of a file of ours, or of a Rhino file: the styles that its texts have.</summary>
    /// <exception cref="CoreException">The file cannot be read, is damaged or is newer.</exception>
    public static string Read(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                throw new CoreException($"There is no file {path}.");
            }
            if (!Path.GetExtension(path).Equals(".3dm", StringComparison.OrdinalIgnoreCase))
            {
                return File.ReadAllText(path);
            }
            using File3dm file = File3dm.Read(path) ?? throw new CoreException("Rhino could not read this file.");
            Dictionary<string, string?> lists = StyleStore.Kinds.ToDictionary(
                k => k.Key(), k => file.Strings.GetValue($"{Section}\\{k}Styles") is { Length: > 0 } text ? text : null);
            (CarriedLayer[] layers, CarriedMaterial[] materials) = StyleCarry.Of(file);
            return StyleBlocks.Add(CoreSession.StylesFromLists(lists, layers, materials), file);
        }
        catch (IOException e)
        {
            throw new CoreException($"The file could not be read: {e.Message}");
        }
    }

    /// <summary>Write the chosen styles of the document to a file of ours.</summary>
    /// <param name="only">Which styles, or null for all.</param>
    /// <returns>What to tell the user.</returns>
    /// <exception cref="CoreException">Nothing to write, or the file cannot be written.</exception>
    public static string Export(DocumentModel model, string path, JsonObject? only)
    {
        StylesText made = model.Core.StylesExport(only, StyleCarry.Layers(model.Doc), StyleCarry.Materials(model.Doc));
        try
        {
            File.WriteAllText(path, StyleBlocks.Add(made.Text, model.Doc));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new CoreException($"The file could not be written: {e.Message}");
        }
        return $"The styles of {string.Join(", ", (made.Kinds ?? []).Select(k => KindOf(k)?.Words().ToLowerInvariant() ?? k))} were written to {path}.";
    }

    /// <summary>What a file has: the names of its styles by kind.</summary>
    public static Dictionary<string, string[]> Contents(DocumentModel model, string path) =>
        model.Core.StylesPlan(Read(path), null).Plan.Contents;

    /// <summary>Take the chosen styles of a file into the document, as one step. Equal ones are not doubled.</summary>
    /// <returns>What to tell the user.</returns>
    /// <exception cref="CoreException">The file is damaged or newer, or a style cannot be used. Nothing changed.</exception>
    public static string Import(DocumentModel model, string path, JsonObject? only)
    {
        string text = Read(path);
        StylesPlan plan = model.Core.StylesPlan(text, only).Plan;
        model.Edit(CoreSession.ImportStyles(text, only));
        (int layers, int materials) = StyleCarry.Ensure(model.Doc, plan.Layers, plan.Materials);
        return Tell(plan, layers, materials, StyleBlocks.Ensure(model.Doc, text, only));
    }

    private static string Tell(StylesPlan plan, int layers, int materials, int blocks)
    {
        int added = plan.Kinds.Values.Sum(k => k.Added.Length), same = plan.Kinds.Values.Sum(k => k.Same.Length);
        string[][] renamed = [.. plan.Kinds.Values.SelectMany(k => k.Renamed)];
        List<string> said = [$"{added + renamed.Length} styles were added."];
        if (same > 0)
        {
            said.Add($"{same} were in the file already and were not added again.");
        }
        if (renamed.Length > 0)
        {
            said.Add($"{renamed.Length} had a name that is taken and got a number: {string.Join(", ", renamed.Select(r => $"{r[0]} is now {r[1]}"))}.");
        }
        if (layers + materials > 0)
        {
            said.Add($"{layers} layers and {materials} materials were made for them.");
        }
        if (blocks > 0)
        {
            said.Add($"{blocks} blocks that they name were brought in.");
        }
        said.AddRange(plan.Notes);
        return string.Join(" ", said);
    }
}
