using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;
using Rhino.UI;
using System.Text.Json.Nodes;

namespace CurvaLite.Commands;

/// <summary>
/// Takes styles from a file of Curva Lite's styles or from a Rhino file: all, those of one kind, or chosen ones, with the layers and
/// materials that they name. One undo step. <c>-StylesImport</c> asks on the command line instead of in windows.
/// </summary>
[System.Runtime.InteropServices.Guid("5b8e2a94-1c3d-4e7f-8b60-9d2a4c6e0f13")]
public sealed class StylesImportCommand : Command
{
    /// <summary>The kind that a styles window wants to take, as the core names it, or null for all.</summary>
    internal static string? Kind { get; set; }

    /// <inheritdoc/>
    public override string EnglishName => "StylesImport";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        string? only = Kind;
        Kind = null;
        string? path = Place(mode);
        if (path is null)
        {
            return Result.Cancel;
        }
        JsonObject? chosen = StylesChoice.Ask(doc, "Styles to take", StyleFiles.Contents(model, path), mode, only);
        if (chosen is null)
        {
            return Result.Cancel;
        }
        RhinoApp.WriteLine(StyleFiles.Import(model, path, chosen));
        doc.Views.Redraw();
        return Result.Success;
    });

    private static string? Place(RunMode mode)
    {
        if (mode != RunMode.Interactive)
        {
            using GetString typed = new();
            typed.SetCommandPrompt("File with the styles (.json, or a .3dm file)");
            return typed.GetLiteralString() == Rhino.Input.GetResult.String ? typed.StringResult().Trim().Trim('"') : null;
        }
        OpenFileDialog dialog = new() { Title = "Import styles", Filter = "Styles (*.json;*.3dm)|*.json;*.3dm" };
        return dialog.ShowOpenDialog() ? dialog.FileName : null;
    }
}
