using CurvaLite.Dwg;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.FileIO;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Writes each chosen layout to a DWG file of its own, with flat lines at true size. A window lists the layouts; a script gives
/// them on the command line, with no window. The model does not change.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a66")]
public sealed class ExportToDwgCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ExportToDWG";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        RhinoPageView[] layouts = DwgSheets.Layouts(doc);
        if (layouts.Length == 0)
        {
            RhinoApp.WriteLine("This model has no layouts, so there is nothing to export.");
            return Result.Nothing;
        }
        // In the window the replace question comes after OK; a script answers it on the command line instead.
        DwgChoice? choice;
        bool? replace = null;
        if (mode == RunMode.Interactive)
        {
            choice = DwgExportDialog.Ask(layouts);
        }
        else
        {
            (choice, replace) = AskInCommandLine(layouts);
        }
        return choice is null ? Result.Cancel : Write(doc, choice, replace, mode);
    });

    /// <summary>Writes the chosen layouts. Files that are there are asked about once, unless the script says what to do.</summary>
    private static Result Write(RhinoDoc doc, DwgChoice choice, bool? replaceAsked, RunMode mode)
    {
        Directory.CreateDirectory(choice.Folder);
        List<(RhinoPageView Layout, string Path)> files = [.. choice.Layouts.Select(l => (l, DwgNames.FileFor(choice.Folder, l)))];
        bool replace = replaceAsked ?? false;
        if (replaceAsked is null && mode == RunMode.Interactive && files.Any(f => System.IO.File.Exists(f.Path)))
        {
            replace = Eto.Forms.MessageBox.Show(
                "Some of these files are there already. Replace them?", Eto.Forms.MessageBoxButtons.YesNo,
                Eto.Forms.MessageBoxType.Question) == Eto.Forms.DialogResult.Yes;
        }
        DwgSettings.Last = choice.Settings;
        int written = 0;
        List<string> notes = [];
        using (EscapeWatch watch = new(doc))
        {
            foreach ((RhinoPageView layout, string path) in files)
            {
                if (watch.Pressed)
                {
                    break;
                }
                if (System.IO.File.Exists(path) && !replace)
                {
                    notes.Add($"{path} was there already and was kept.");
                    continue;
                }
                try
                {
                    notes.AddRange(DwgSheets.Write(doc, layout, path, choice.Settings.ToRhino(), watch));
                    written++;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    RhinoApp.WriteLine($"{path} could not be written: {error.Message}");
                }
            }
            if (watch.Pressed)
            {
                notes.Add("Stopped with Esc. The files that were done are kept, and the one that was being written is not made.");
            }
        }
        foreach (string note in notes)
        {
            RhinoApp.WriteLine(note);
        }
        RhinoApp.WriteLine($"{written} of {files.Count} files were written to {choice.Folder}.");
        return written > 0 ? Result.Success : Result.Cancel;
    }

    /// <summary>The window's choices given on the command line: the options, then the layouts by name or All, then the folder.</summary>
    private static (DwgChoice? Choice, bool? Replace) AskInCommandLine(RhinoPageView[] layouts)
    {
        DwgSettings last = DwgSettings.Last;
        OptionToggle replace = new(false, "No", "Yes");
        OptionToggle lightweight = new(last.LightweightPolylines, "No", "Yes");
        OptionToggle fullPath = new(last.FullLayerPath, "No", "Yes");
        string[] versions = [.. DwgNames.Versions.Select(v => v.Name.Replace("AutoCAD ", "Acad"))];
        int version = Math.Max(0, Array.FindIndex(DwgNames.Versions, v => v.Version == last.Version));
        int colour = last.TrueColour ? 0 : 1;
        using (GetOption ask = new())
        {
            ask.SetCommandPrompt("Options of the files. Press Enter to continue");
            ask.AcceptNothing(true);
            ask.AddOptionToggle("Replace", ref replace);
            int versionOption = ask.AddOptionList("Version", versions, version);
            ask.AddOptionToggle("LightweightPolylines", ref lightweight);
            ask.AddOptionToggle("FullLayerPath", ref fullPath);
            int colourOption = ask.AddOptionList("Colour", ["RGB", "Index"], colour);
            for (GetResult result = ask.Get(); result != GetResult.Nothing; result = ask.Get())
            {
                if (result != GetResult.Option)
                {
                    return (null, null);
                }
                if (ask.OptionIndex() == versionOption)
                {
                    version = ask.Option().CurrentListOptionIndex;
                }
                else if (ask.OptionIndex() == colourOption)
                {
                    colour = ask.Option().CurrentListOptionIndex;
                }
            }
        }
        DwgSettings settings = new(DwgNames.Versions[version].Version, lightweight.CurrentValue, fullPath.CurrentValue, colour == 0);
        using GetString names = new();
        names.SetCommandPrompt("Layouts to export, separated by semicolons, or All");
        if (names.GetLiteralString() != GetResult.String)
        {
            return (null, null);
        }
        string wanted = names.StringResult().Trim().Trim('"');
        List<RhinoPageView> chosen = wanted.Equals("All", StringComparison.OrdinalIgnoreCase)
            ? [.. layouts]
            : [.. layouts.Where(l => wanted.Split(';').Any(w => string.Equals(w.Trim(), l.PageName, StringComparison.OrdinalIgnoreCase)))];
        if (chosen.Count == 0)
        {
            RhinoApp.WriteLine($"No layout is called “{wanted}”.");
            return (null, null);
        }
        using GetString folder = new();
        folder.SetCommandPrompt("Folder for the DWG files");
        if (folder.GetLiteralString() != GetResult.String)
        {
            return (null, null);
        }
        return (new DwgChoice(chosen, folder.StringResult().Trim().Trim('"'), settings), replace.CurrentValue);
    }
}
