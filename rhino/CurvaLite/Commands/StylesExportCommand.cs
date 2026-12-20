using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;
using Rhino.UI;
using System.Text.Json.Nodes;

namespace CurvaLite.Commands;

/// <summary>
/// Writes styles to a file of Curva Lite's own: all of them, those of one kind, or chosen ones. The layers and materials that they name
/// go along. <c>-StylesExport</c> asks on the command line instead of in windows.
/// </summary>
[System.Runtime.InteropServices.Guid("0d2f7c1e-6a4b-4f0e-9a51-3c7e5b1d8a21")]
public sealed class StylesExportCommand : Command
{
    /// <summary>The kind that a styles window wants to write, as the core names it, or null for all.</summary>
    internal static string? Kind { get; set; }

    /// <inheritdoc/>
    public override string EnglishName => "StylesExport";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        string? only = Kind;
        Kind = null;
        Dictionary<string, string[]> contents = model.Core.StylesContents();
        JsonObject? chosen = StylesChoice.Ask(doc, "Styles to write", contents, mode, only);
        if (chosen is null)
        {
            return Result.Cancel;
        }
        string? path = Place(mode);
        if (path is null)
        {
            return Result.Cancel;
        }
        RhinoApp.WriteLine(StyleFiles.Export(model, path, chosen));
        return Result.Success;
    });

    private static string? Place(RunMode mode)
    {
        if (mode != RunMode.Interactive)
        {
            using GetString typed = new();
            typed.SetCommandPrompt("File to write the styles to");
            return typed.GetLiteralString() == Rhino.Input.GetResult.String ? typed.StringResult().Trim().Trim('"') : null;
        }
        SaveFileDialog dialog = new() { Title = "Export styles", Filter = "Curva Lite styles (*.json)|*.json", FileName = "Curva Lite styles.json" };
        return dialog.ShowSaveDialog() ? dialog.FileName : null;
    }
}
