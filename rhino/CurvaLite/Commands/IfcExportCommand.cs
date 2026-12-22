using System.Text.Json.Nodes;

using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// The choices for an IFC file. They are kept with the document. With <see cref="Always"/> the command that writes the file
/// does not ask for them again.
/// </summary>
internal sealed record IfcChoices(string Project, Guid? Level, bool Always)
{
    private static DocumentText Text(RhinoDoc doc) => new(doc, "IfcExport");

    /// <summary>What the document has kept, or the starting choices.</summary>
    public static IfcChoices Of(RhinoDoc doc)
    {
        JsonNode? saved = Text(doc).Value is { } text ? JsonNode.Parse(text) : null;
        return new(
            saved?["project"]?.GetValue<string>() ?? "",
            saved?["level"]?.GetValue<string>() is { } level ? Guid.Parse(level) : null,
            saved?["always"]?.GetValue<bool>() ?? false);
    }

    public void Keep(RhinoDoc doc) =>
        Text(doc).Write(new JsonObject { ["project"] = Project, ["level"] = Level?.ToString(), ["always"] = Always }.ToJsonString());

    /// <summary>Ask for the choices on the command line. Enter keeps them. Null when the user cancelled.</summary>
    public static IfcChoices? Ask(RhinoDoc doc, IfcChoices now, RunMode mode = RunMode.Scripted)
    {
        if (mode == RunMode.Interactive)
        {
            using UI.IfcExportWindow window = new(doc, now);
            return window.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow);
        }
        Level[] levels = [.. LevelStore.Of(doc).List.Buildings.SelectMany(b => b.Levels)];
        // The first choice is every level.
        int level = Array.FindIndex(levels, l => l.Id == now.Level) + 1;
        string project = now.Project;
        OptionToggle always = new(now.Always, "No", "Yes");
        using GetOption ask = new();
        ask.SetCommandPrompt("IFC 4.3 options. Press Enter to go on");
        ask.AcceptNothing(true);
        while (true)
        {
            ask.ClearCommandOptions();
            int chooseLevel = ask.AddOptionList("Level", ["AllLevels", .. levels.Select(l => l.Name)], level);
            int name = ask.AddOption("ProjectName", string.IsNullOrEmpty(project) ? "file name" : project);
            ask.AddOptionToggle("AlwaysUseTheseSettings", ref always);
            GetResult result = ask.Get();
            if (result == GetResult.Nothing)
            {
                return new(project, level == 0 ? null : levels[level - 1].Id, always.CurrentValue);
            }
            if (result != GetResult.Option)
            {
                return null;
            }
            int picked = ask.OptionIndex();
            if (picked == chooseLevel)
            {
                level = ask.Option().CurrentListOptionIndex;
            }
            else if (picked == name)
            {
                using GetString typed = new();
                typed.SetCommandPrompt("Name of the project in the file");
                typed.AcceptNothing(true);
                if (typed.GetLiteralString() == GetResult.String)
                {
                    project = typed.StringResult().Trim();
                }
            }
        }
    }
}

/// <summary>
/// Writes the objects of every level, or of one, to an IFC 4.3 file. What the file cannot hold yet is said in the message
/// at the end. With <c>Selected</c>, only the selected objects are written.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7aa1")]
public sealed class ExportToIfcCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ExportToIFC";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => Run(doc, mode, false);

    /// <summary>Write the file, of everything or only of what is selected.</summary>
    internal static Result Run(RhinoDoc doc, RunMode mode, bool selected) => DrawingPrompts.Guarded(() =>
    {
        IfcChoices choices = IfcChoices.Of(doc);
        if (!choices.Always)
        {
            if (IfcChoices.Ask(doc, choices, mode) is not { } asked)
            {
                return Result.Cancel;
            }
            choices = asked;
            choices.Keep(doc);
        }
        if (Place(doc, mode) is not { } path)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        JsonObject options = new()
        {
            ["project"] = choices.Project.Length > 0 ? choices.Project : Path.GetFileNameWithoutExtension(path),
            ["level"] = choices.Level?.ToString(),
        };
        if (selected)
        {
            options["only"] = new JsonArray([.. doc.Objects.GetSelectedObjects(false, false).Select(o => (JsonNode?)o.Id.ToString())]);
        }
        IfcWritten done = model.Core.ExportIfc(LevelStore.Of(doc).List, options, path);
        RhinoApp.WriteLine(done.Message);
        return Result.Success;
    });

    private static string? Place(RhinoDoc doc, RunMode mode)
    {
        string name = string.IsNullOrEmpty(doc.Name) ? "Model" : Path.GetFileNameWithoutExtension(doc.Name);
        if (mode != RunMode.Interactive)
        {
            using GetString typed = new();
            typed.SetCommandPrompt("File (.ifc)");
            return typed.GetLiteralString() == GetResult.String ? typed.StringResult().Trim().Trim('"') : null;
        }
        Rhino.UI.SaveFileDialog dialog = new() { Title = "Export to IFC", Filter = "IFC (*.ifc)|*.ifc", FileName = $"{name}.ifc" };
        return dialog.ShowSaveDialog() ? dialog.FileName : null;
    }
}

/// <summary>Writes only the selected objects to an IFC file, as <c>ExportToIFC</c> does.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7aa3")]
public sealed class ExportSelectedToIfcCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ExportSelectedToIFC";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => ExportToIfcCommand.Run(doc, mode, true);
}

/// <summary>The choices for an IFC file: the level, the name of the project, and whether to ask each time.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7aa2")]
public sealed class IfcExportOptionsCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "IfcExportOptions";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (IfcChoices.Ask(doc, IfcChoices.Of(doc), mode) is not { } asked)
        {
            return Result.Cancel;
        }
        asked.Keep(doc);
        return Result.Success;
    });
}
