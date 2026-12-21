using CurvaLite.Core;
using CurvaLite.Gh;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>
/// Makes a style from a Grasshopper file. <c>GrasshopperStyle</c> opens the wizard; <c>-GrasshopperStyle</c> asks for the same on the
/// command line: the file, the name, who changes each input and where each piece shows.
/// </summary>
[System.Runtime.InteropServices.Guid("3f6c1d0a-8b0e-4b7c-9d4e-5a2f9b6c7e41")]
public sealed class GrasshopperStyleCommand : Command
{
    private static readonly string[] Who = ["Definition", "Object", "Style"];

    /// <inheritdoc/>
    public override string EnglishName => "GrasshopperStyle";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) =>
        DrawingPrompts.Guarded(() => mode == RunMode.Interactive ? Wizard(Models.For(doc)) : CommandLine(Models.For(doc)));

    /// <summary>Column or beam: an option of the first prompt, so that a button can say it. Enter means column.</summary>
    private static ObjectKind? AskKind()
    {
        GetOption get = new();
        get.SetCommandPrompt("Style of");
        get.AcceptNothing(true);
        int column = get.AddOption("Column"), beam = get.AddOption("Beam");
        switch (get.Get())
        {
            case GetResult.Nothing:
                return ObjectKind.Column;
            case GetResult.Option:
                return get.OptionIndex() == beam ? ObjectKind.Beam : get.OptionIndex() == column ? ObjectKind.Column : null;
            default:
                return null;
        }
    }

    private static Result Wizard(DocumentModel model)
    {
        if (AskKind() is not { } kind)
        {
            return Result.Cancel;
        }
        ProfileStyle? made = GhStyleDialogs.Run(model.Doc, kind, Names(model, kind), null, RhinoEtoApp.MainWindowForDocument(model.Doc));
        return made is null ? Result.Cancel : Add(model, kind, made);
    }

    private static string[] Names(DocumentModel model, ObjectKind kind) => [.. model.StylesOf(kind).Styles.Select(s => s.Name)];

    private static Result Add(DocumentModel model, ObjectKind kind, ProfileStyle style)
    {
        model.EditAsAction("Add Grasshopper style", Edits.AddStyle(style, kind));
        RhinoApp.WriteLine($"{kind.Words()} style “{style.Name}” was made from {style.Grasshopper!.FileName}.");
        return Result.Success;
    }

    private static Result CommandLine(DocumentModel model)
    {
        // The file comes first, as always; Beam is an option of that prompt.
        GetString ask = new();
        ask.SetCommandPrompt("Grasshopper file");
        int beamOption = ask.AddOption("Beam");
        ObjectKind kind = ObjectKind.Column;
        GetResult got;
        while ((got = ask.Get()) == GetResult.Option)
        {
            kind = ask.OptionIndex() == beamOption ? ObjectKind.Beam : ObjectKind.Column;
        }
        string? file = got == GetResult.String ? ask.StringResult() : null;
        if (string.IsNullOrWhiteSpace(file))
        {
            return Result.Cancel;
        }
        GhStyle style;
        try
        {
            GhLoader.Ensure();
            style = GhReader.Read(Path.GetFileName(file), File.ReadAllBytes(file.Trim('"')));
        }
        catch (Exception e) when (e is GhException or IOException)
        {
            RhinoApp.WriteLine(e is GhException ? e.Message : "This file can't be read as a Grasshopper definition.");
            return Result.Failure;
        }
        string name = Path.GetFileNameWithoutExtension(file);
        if (RhinoGet.GetString("Style name", true, ref name) != Result.Success || name.Trim().Length == 0)
        {
            return Result.Cancel;
        }
        if (Choose(style) is not { } chosen)
        {
            return Result.Cancel;
        }
        style = chosen;
        if (!style.Pieces.Any(p => p.Preview))
        {
            RhinoApp.WriteLine("Tick at least one piece for Preview.");
            return Result.Failure;
        }
        GhTrust.Grant(style);
        return Add(model, kind, GhStyleDialogs.Basis(kind, name.Trim(), style));
    }

    /// <summary>Options for each parameter: who changes an input, and what each piece and output shows. Enter finishes.</summary>
    private static GhStyle? Choose(GhStyle style)
    {
        int[] who = [.. style.Inputs.Select(i => Math.Max(0, Array.FindIndex(Who, w => w.Equals(i.Editable, StringComparison.OrdinalIgnoreCase))))];
        OptionToggle[] model = [.. style.Pieces.Select(p => new OptionToggle(p.Model, "No", "Yes"))];
        OptionToggle[] preview = [.. style.Pieces.Select(p => new OptionToggle(p.Preview, "No", "Yes"))];
        OptionToggle[] shown = [.. style.Outputs.Select(o => new OptionToggle(o.Shown, "No", "Yes"))];
        GetOption get = new();
        get.SetCommandPrompt("Parameters (Enter to make the style, Esc to cancel)");
        get.AcceptNothing(true);
        while (true)
        {
            get.ClearCommandOptions();
            int[] lists = new int[who.Length];
            for (int i = 0; i < style.Inputs.Length; i++)
            {
                lists[i] = get.AddOptionList("Editable" + OptionId(style.Inputs[i].Name), Who, who[i]);
            }
            for (int i = 0; i < style.Pieces.Length; i++)
            {
                get.AddOptionToggle("Model" + OptionId(style.Pieces[i].Name), ref model[i]);
                get.AddOptionToggle("Preview" + OptionId(style.Pieces[i].Name), ref preview[i]);
            }
            for (int i = 0; i < style.Outputs.Length; i++)
            {
                get.AddOptionToggle("Show" + OptionId(style.Outputs[i].Name), ref shown[i]);
            }
            GetResult got = get.Get();
            if (got == GetResult.Cancel)
            {
                return null;
            }
            if (got != GetResult.Option)
            {
                break;
            }
            int chosen = Array.IndexOf(lists, get.OptionIndex());
            if (chosen >= 0)
            {
                who[chosen] = get.Option().CurrentListOptionIndex;
            }
        }
        return style with
        {
            Inputs = [.. style.Inputs.Select((input, i) => input with { Editable = Who[who[i]].ToLowerInvariant() })],
            Pieces = [.. style.Pieces.Select((p, i) => p with { Model = model[i].CurrentValue, Preview = preview[i].CurrentValue })],
            Outputs = [.. style.Outputs.Select((o, i) => o with { Shown = shown[i].CurrentValue })],
        };
    }
    /// <summary>An option name has letters and digits only.</summary>
    private static string OptionId(string name) => new([.. name.Where(char.IsLetterOrDigit)]);
}
