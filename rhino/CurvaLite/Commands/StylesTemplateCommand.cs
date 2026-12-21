using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.FileIO;
using Rhino.Input.Custom;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>
/// Makes a template file with the ready styles of every kind of object, in millimetres with a tolerance of 1 mm, for Rhino's template
/// folder. It only runs when the user asks: Curva Lite never writes into Rhino's folders by itself. The name of the file is shown
/// before it is written.
/// </summary>
[System.Runtime.InteropServices.Guid("a7c41e68-2d9b-4b35-86f2-1e0d5a3b9c47")]
public sealed class StylesTemplateCommand : Command
{
    /// <summary>The name that the template has when the user does not choose another.</summary>
    internal const string FileName = "Curva Lite.3dm";

    /// <inheritdoc/>
    public override string EnglishName => "StylesTemplate";

    /// <summary>Rhino's folder for templates.</summary>
    internal static string Folder => Rhino.ApplicationSettings.FileSettings.TemplateFolder;

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        string suggested = Path.Combine(Folder, FileName);
        string? path;
        if (mode == RunMode.Interactive)
        {
            SaveFileDialog dialog = new() { Title = "Save the template", Filter = "Rhino template (*.3dm)|*.3dm", FileName = suggested };
            path = dialog.ShowSaveDialog() ? dialog.FileName : null;
        }
        else
        {
            using GetString typed = new();
            typed.SetCommandPrompt($"File of the template. Press Enter for {suggested}");
            typed.AcceptNothing(true);
            Rhino.Input.GetResult got = typed.GetLiteralString();
            path = got == Rhino.Input.GetResult.Nothing ? suggested : got == Rhino.Input.GetResult.String ? typed.StringResult().Trim().Trim('"') : null;
            if (path is not null && File.Exists(path))
            {
                RhinoApp.WriteLine($"{path} exists already. Give another name, or delete it first.");
                return Result.Cancel;
            }
        }
        if (path is null)
        {
            return Result.Cancel;
        }
        Make(path);
        RhinoApp.WriteLine($"The template was written to {path}.");
        return Result.Success;
    });

    /// <summary>Write the template: the ready styles of every kind, millimetres, a tolerance of 1 mm.</summary>
    /// <exception cref="CoreException">The file could not be written.</exception>
    internal static void Make(string path)
    {
        using File3dm file = new();
        file.Settings.ModelUnitSystem = UnitSystem.Millimeters;
        file.Settings.ModelAbsoluteTolerance = 1;
        foreach (ObjectKind kind in StyleStore.Kinds)
        {
            file.Strings.SetString($"CurvaLite\\{kind}Styles", CoreSession.Defaults.GetProperty($"{kind.Key()}_styles").GetRawText());
        }
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }
            if (!file.Write(path, 8))
            {
                throw new CoreException("Rhino could not write the file.");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new CoreException($"The file could not be written: {e.Message}");
        }
    }
}
