using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>
/// Opens the window with the styles of section lines, plan drawings or section drawings. OK makes all changes one undo step.
/// The form with a hyphen asks on the command line for the same things.
/// </summary>
public abstract class DrawingStylesCommand : Command
{
    private protected abstract StylesOf Of { get; }

    /// <inheritdoc/>
    public override string EnglishName => Of switch { StylesOf.Section => "SectionStyles", StylesOf.Plan => "PlanViewStyles", _ => "SectionViewStyles" };

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
        mode == RunMode.Interactive ? Show(doc, Of) : Type(doc, Of));

    private static Result Show(RhinoDoc doc, StylesOf of)
    {
        using DrawingStylesWindow window = new(doc, of);
        window.UseRhinoStyle();
        if (!window.ShowSemiModal(doc, RhinoEtoApp.MainWindowForDocument(doc)))
        {
            return Result.Cancel;
        }
        window.Write();
        doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>Change the styles by typing: choose a way, a style and then a value, until Enter.</summary>
    private static Result Type(RhinoDoc doc, StylesOf of)
    {
        using DrawingStylesWindow window = new(doc, of);
        while (true)
        {
            using GetOption get = new();
            get.SetCommandPrompt($"{of.Words()} styles");
            get.AcceptNothing(true);
            int list = get.AddOption("List"), add = get.AddOption("New"), copy = get.AddOption("Duplicate"),
                delete = get.AddOption("Delete"), change = get.AddOption("Change");
            GetResult result = get.Get();
            if (result == GetResult.Nothing)
            {
                window.Write();
                doc.Views.Redraw();
                return Result.Success;
            }
            if (result != GetResult.Option)
            {
                return Result.Cancel;
            }
            int chosen = get.Option().Index;
            if (chosen == list)
            {
                window.Known.ToList().ForEach(s => RhinoApp.WriteLine(s["name"]!.GetValue<string>()));
            }
            else if (chosen == add)
            {
                window.New();
            }
            else if (AskStyle(window) is { } style)
            {
                window.Select(style);
                if (chosen == copy)
                {
                    window.Duplicate();
                }
                else if (chosen == delete)
                {
                    window.Delete();
                }
                else if (chosen == change)
                {
                    ChangeValues(window);
                }
            }
            if (window.Message.Length > 0)
            {
                RhinoApp.WriteLine(window.Message);
            }
        }
    }

    private static string? AskStyle(DrawingStylesWindow window)
    {
        using GetString get = new();
        get.SetCommandPrompt("Style");
        foreach (string name in window.Known.Select(s => SettingField.AsOption(s["name"]!.GetValue<string>())).Distinct()
            .Where(CommandLineOption.IsValidOptionName))
        {
            get.AddOption(name);
        }
        get.AcceptNothing(true);
        string? typed = get.Get() switch
        {
            GetResult.String => get.StringResult(),
            GetResult.Option => get.Option().EnglishName,
            _ => null,
        };
        string? found = window.Known.Select(s => s["name"]!.GetValue<string>()).FirstOrDefault(n => typed is not null && SettingField.Means(typed, n));
        if (typed is not null && found is null)
        {
            RhinoApp.WriteLine($"There is no style “{typed}”.");
        }
        return found;
    }

    /// <summary>One value after the other, until Enter. The name of a value is its label without spaces.</summary>
    private static void ChangeValues(DrawingStylesWindow window)
    {
        while (true)
        {
            using GetOption get = new();
            get.SetCommandPrompt("Value to change");
            get.AcceptNothing(true);
            Dictionary<string, string> options = [];
            foreach (StyleField field in window.Fields.Prepend(new StyleField(["name"], "Name", StyleValue.Text)))
            {
                string option = SettingField.AsOption(field.Label.Replace("(", "").Replace(")", "").Replace("#rrggbb", "").Replace("mm", "").Trim());
                option = option.TrimEnd('_');
                if (CommandLineOption.IsValidOptionName(option) && options.TryAdd(option, field.Key))
                {
                    get.AddOption(option);
                }
            }
            if (get.Get() != GetResult.Option)
            {
                return;
            }
            string key = options[get.Option().EnglishName];
            using GetString ask = new();
            ask.SetCommandPrompt($"New value of {get.Option().EnglishName}");
            ask.AcceptNothing(true);
            if (ask.GetLiteralString() == GetResult.String)
            {
                window.Type(key, ask.StringResult());
                if (window.Message.Length > 0)
                {
                    RhinoApp.WriteLine(window.Message);
                }
            }
        }
    }
}
