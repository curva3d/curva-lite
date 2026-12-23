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

    /// <summary>The kind of style: an option of the first prompt, so that a button can say it. Enter means column.</summary>
    private static ObjectKind? AskKind()
    {
        GetOption get = new();
        get.SetCommandPrompt("Style of");
        get.AcceptNothing(true);
        int column = get.AddOption("Column"), beam = get.AddOption("Beam"), door = get.AddOption("Door"), window = get.AddOption("Window"),
            railing = get.AddOption("Railing"), curtainWall = get.AddOption("CurtainWall"), wall = get.AddOption("Wall"),
            furniture = get.AddOption("Furniture"), element = get.AddOption("Element"), annotation = get.AddOption("Annotation");
        switch (get.Get())
        {
            case GetResult.Nothing:
                return ObjectKind.Column;
            case GetResult.Option:
                return get.OptionIndex() == wall ? ObjectKind.Wall : get.OptionIndex() == furniture ? ObjectKind.Furniture
                    : get.OptionIndex() == element ? ObjectKind.Element : get.OptionIndex() == annotation ? ObjectKind.Annotation
                    : get.OptionIndex() == railing ? ObjectKind.Railing : get.OptionIndex() == curtainWall ? ObjectKind.CurtainWall
                    : get.OptionIndex() == beam ? ObjectKind.Beam : get.OptionIndex() == column ? ObjectKind.Column
                    : get.OptionIndex() == door ? ObjectKind.Door : get.OptionIndex() == window ? ObjectKind.Window : null;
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
        IStyle? made = GhStyleDialogs.Run(model.Doc, kind, Names(model, kind), null, RhinoEtoApp.MainWindowForDocument(model.Doc), model.StylesOf(kind).Styles.FirstOrDefault());
        return made is null ? Result.Cancel : Add(model, kind, made);
    }

    private static string[] Names(DocumentModel model, ObjectKind kind) => [.. model.StylesOf(kind).Styles.Select(s => s.Name)];

    private static Result Add(DocumentModel model, ObjectKind kind, IStyle style)
    {
        model.EditAsAction("Add Grasshopper style", Edits.AddStyle(style, kind));
        RhinoApp.WriteLine($"{kind.Words()} style “{style.Name}” was made from {GhStyleDialogs.Of(style)!.FileName}.");
        return Result.Success;
    }

    private static Result CommandLine(DocumentModel model)
    {
        // The file comes first, as always; Beam is an option of that prompt.
        GetString ask = new();
        ask.SetCommandPrompt("Grasshopper file");
        int beamOption = ask.AddOption("Beam"), doorOption = ask.AddOption("Door"), windowOption = ask.AddOption("Window");
        int railingOption = ask.AddOption("Railing"), curtainWallOption = ask.AddOption("CurtainWall"), wallOption = ask.AddOption("Wall");
        int furnitureOption = ask.AddOption("Furniture"), elementOption = ask.AddOption("Element"), annotationOption = ask.AddOption("Annotation");
        ObjectKind kind = ObjectKind.Column;
        GetResult got;
        while ((got = ask.Get()) == GetResult.Option)
        {
            kind = ask.OptionIndex() == wallOption ? ObjectKind.Wall
                : ask.OptionIndex() == furnitureOption ? ObjectKind.Furniture
                : ask.OptionIndex() == elementOption ? ObjectKind.Element
                : ask.OptionIndex() == annotationOption ? ObjectKind.Annotation
                : ask.OptionIndex() == railingOption ? ObjectKind.Railing
                : ask.OptionIndex() == curtainWallOption ? ObjectKind.CurtainWall
                : ask.OptionIndex() == beamOption ? ObjectKind.Beam
                : ask.OptionIndex() == doorOption ? ObjectKind.Door
                : ask.OptionIndex() == windowOption ? ObjectKind.Window : ObjectKind.Column;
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
        if (GhStyleDialogs.IsHosted(kind))
        {
            // As in the wizard: the hole comes first, as what is chosen for it is no part.
            style = style.ForHosted();
            style = style with { Hole = AskHole(style) };
        }
        if (GhStyleDialogs.IsAlongPath(kind))
        {
            style = GhWizard.Link(style, kind == ObjectKind.Wall);
            if (style.Path is null)
            {
                RhinoApp.WriteLine("The definition needs a curve input that gets the path.");
                return Result.Failure;
            }
        }
        else if (style.Points.Length > 0)
        {
            string point = "None";
            if (RhinoGet.GetString("Insert point (None, or a point input)", true, ref point) != Result.Success)
            {
                return Result.Cancel;
            }
            style = style with { InsertPoint = style.Points.FirstOrDefault(p => p.Equals(point.Trim(), StringComparison.OrdinalIgnoreCase)) };
        }
        if (Choose(style) is not { } chosen)
        {
            return Result.Cancel;
        }
        style = chosen;
        if (style.Parts.Any() && !style.Parts.Any(p => p.Preview))
        {
            RhinoApp.WriteLine("Tick at least one piece for Preview.");
            return Result.Failure;
        }
        if (GhStyleDialogs.IsHosted(kind) || GhStyleDialogs.IsAlongPath(kind))
        {
            GhTrust.Grant(style);
            return AddToFirst(model, kind, name.Trim(), style);
        }
        GhTrust.Grant(style);
        IStyle made = GhStyleDialogs.IsFromBlocks(kind)
            ? GhStyleDialogs.Placed(model.Doc, kind, name.Trim(), style)
            : GhStyleDialogs.Basis(kind, name.Trim(), style);
        return Add(model, kind, made);
    }

    /// <summary>What cuts the hole in the wall: Auto, the box around all parts, or the name of an output.</summary>
    private static System.Text.Json.Nodes.JsonNode? AskHole(GhStyle style)
    {
        string hole = "Auto";
        if (RhinoGet.GetString("Opening profile (Auto, or the name of an output)", true, ref hole) != Result.Success)
        {
            return null;
        }
        string? output = style.Pieces.Select(p => p.Name).Concat(style.Outputs.Select(o => o.Name)).FirstOrDefault(n => n.Equals(hole.Trim(), StringComparison.OrdinalIgnoreCase));
        return output is null ? null : new System.Text.Json.Nodes.JsonObject { ["output"] = output };
    }

    /// <summary>Add a style of a kind that is not made from a profile: its first style with the definition in it.</summary>
    private static Result AddToFirst(DocumentModel model, ObjectKind kind, string name, GhStyle style)
    {
        return Add(model, kind, GhStyleDialogs.With(model.StylesOf(kind).Styles.First(), style).Named(name));
    }

    /// <summary>Options for each parameter: who changes an input, and what each piece and output shows. Enter finishes.</summary>
    private static GhStyle? Choose(GhStyle style)
    {
        GhInput[] inputs = [.. style.Listed];
        GhPiece[] parts = [.. style.Parts];
        int[] who = [.. inputs.Select(i => Math.Max(0, Array.FindIndex(Who, w => w.Equals(i.Editable, StringComparison.OrdinalIgnoreCase))))];
        OptionToggle[] model = [.. parts.Select(p => new OptionToggle(p.Model, "No", "Yes"))];
        OptionToggle[] plan = [.. parts.Select(p => new OptionToggle(p.Plan, "No", "Yes"))];
        OptionToggle[] preview = [.. parts.Select(p => new OptionToggle(p.Preview, "No", "Yes"))];
        OptionToggle[] shown = [.. style.Outputs.Select(o => new OptionToggle(o.Shown, "No", "Yes"))];
        GetOption get = new();
        get.SetCommandPrompt("Parameters (Enter to make the style, Esc to cancel)");
        get.AcceptNothing(true);
        while (true)
        {
            get.ClearCommandOptions();
            int[] lists = new int[who.Length];
            for (int i = 0; i < inputs.Length; i++)
            {
                lists[i] = get.AddOptionList("Editable" + OptionId(inputs[i].Name), Who, who[i]);
            }
            for (int i = 0; i < parts.Length; i++)
            {
                get.AddOptionToggle("Model" + OptionId(parts[i].Name), ref model[i]);
                get.AddOptionToggle("Plan" + OptionId(parts[i].Name), ref plan[i]);
                get.AddOptionToggle("Preview" + OptionId(parts[i].Name), ref preview[i]);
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
            Inputs = [.. style.Inputs.Select(input => Array.IndexOf(inputs, input) is var i && i >= 0 ? input with { Editable = Who[who[i]].ToLowerInvariant() } : input)],
            Pieces = [.. style.Pieces.Select(p => Array.IndexOf(parts, p) is var i && i >= 0 ? p with { Model = model[i].CurrentValue, Plan = plan[i].CurrentValue, Preview = preview[i].CurrentValue } : p)],
            Outputs = [.. style.Outputs.Select((o, i) => o with { Shown = shown[i].CurrentValue })],
        };
    }
    /// <summary>An option name has letters and digits only.</summary>
    private static string OptionId(string name) => new([.. name.Where(char.IsLetterOrDigit)]);
}
