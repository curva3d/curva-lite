using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// What a command that makes a drawing asks besides its points: the style, the scale, the plan type, whether the boundary
/// or the projection shows. Each is an option on the command line, and the style also has a window.
/// </summary>
internal sealed class DrawingOptions(RhinoDoc doc, StylesOf of)
{
    /// <summary>The name of the style that the drawing starts with.</summary>
    public string Style { get; private set; } = StyleLists.Names(doc, of)[0];

    /// <summary>How many times larger than the model it is shown.</summary>
    public double Scale { get; private set; } = 1;

    /// <summary>Whether it is a ceiling plan.</summary>
    public bool IsCeiling { get; private set; }

    /// <summary>Start with a ceiling plan chosen, as the panel of levels asks.</summary>
    internal void StartAsCeiling() => IsCeiling = true;

    /// <summary>Whether the edge of the area shows, or null for what a new drawing starts with.</summary>
    public bool? ShowBoundary { get; private set; }

    /// <summary>Whether a section shows what is behind the cut, or null for what a new drawing starts with.</summary>
    public bool? ShowProjection { get; private set; }

    /// <summary>Whether it is made again by itself.</summary>
    public bool AutoUpdate { get; private set; }

    /// <summary>The first window: the style. False when the user cancels. A script has no window.</summary>
    public bool AskWindow(bool isInteractive)
    {
        if (StyleChoiceWindow.Ask(doc, of, Style, isInteractive) is not { } chosen)
        {
            return false;
        }
        Style = chosen;
        return true;
    }

    /// <summary>The names of the options, which a command adds to its prompt.</summary>
    public void AddTo(GetBaseClass get)
    {
        get.AddOption("Style");
        get.AddOption("Scale");
        get.AddOption("AutoUpdate", AutoUpdate ? "Yes" : "No");
        if (of == StylesOf.Plan)
        {
            get.AddOption("PlanType", IsCeiling ? "Ceiling" : "Floor");
            get.AddOption("ShowBoundary", ShowBoundary == false ? "No" : "Yes");
        }
        else
        {
            get.AddOption("ShowProjection", ShowProjection == false ? "No" : "Yes");
        }
    }

    /// <summary>All the options in one prompt, until Enter. A command whose first prompt takes typed text uses it, so that text is not read as an option.</summary>
    public void Ask()
    {
        while (true)
        {
            using GetOption get = new();
            get.SetCommandPrompt("Options of the drawing, Enter when done");
            get.AcceptNothing(true);
            AddTo(get);
            if (get.Get() != GetResult.Option || !Handle(get.Option().EnglishName))
            {
                return;
            }
        }
    }

    /// <summary>Do what an option says. False when the option is not one of these.</summary>
    public bool Handle(string option)
    {
        switch (option)
        {
            case "Style":
                Style = AskStyle();
                return true;
            case "Scale":
                Scale = AskScale();
                return true;
            case "AutoUpdate":
                AutoUpdate = !AutoUpdate;
                return true;
            case "PlanType":
                IsCeiling = !IsCeiling;
                return true;
            case "ShowBoundary":
                ShowBoundary = ShowBoundary == false;
                return true;
            case "ShowProjection":
                ShowProjection = ShowProjection == false;
                return true;
            default:
                return false;
        }
    }

    /// <summary>The settings that are not the starting ones, for the core.</summary>
    public JsonObject Settings()
    {
        JsonObject settings = [];
        // The style that every file starts with changes nothing, so a drawing does not keep it.
        if (StyleLists.Find(doc, of, Style) is { } style && !StyleLists.IsStarting(of, style))
        {
            settings["drawing_style"] = style;
        }
        if (Scale != 1)
        {
            settings["scale"] = Scale;
        }
        if (IsCeiling)
        {
            settings["plan_type"] = "ceiling";
        }
        if (AutoUpdate)
        {
            settings["auto_update"] = true;
        }
        if (ShowBoundary is { } boundary)
        {
            settings["show_boundary"] = boundary;
        }
        if (ShowProjection is { } projection)
        {
            settings["show_projection"] = projection;
        }
        return settings;
    }

    private string AskStyle()
    {
        string[] names = StyleLists.Names(doc, of);
        using GetString get = new();
        get.SetCommandPrompt("Style");
        get.SetDefaultString(Style);
        get.AcceptNothing(true);
        foreach (string name in names.Select(SettingField.AsOption).Distinct().Where(CommandLineOption.IsValidOptionName))
        {
            get.AddOption(name);
        }
        string? typed = get.Get() switch
        {
            GetResult.String => get.StringResult(),
            GetResult.Option => get.Option().EnglishName,
            _ => null,
        };
        string? found = typed is null ? null : names.FirstOrDefault(n => SettingField.Means(typed, n));
        if (typed is not null && found is null)
        {
            RhinoApp.WriteLine($"There is no style “{typed}”.");
        }
        return found ?? Style;
    }

    private double AskScale()
    {
        using GetNumber get = new();
        get.SetCommandPrompt("Scale of the drawing, as a factor. 1 is true size");
        get.SetDefaultNumber(Scale);
        get.SetLowerLimit(1e-6, false);
        return get.Get() == GetResult.Number ? get.Number() : Scale;
    }

    /// <summary>A number as text, for messages.</summary>
    public static string Show(double value) => value.ToString("0.######", CultureInfo.CurrentCulture);
}
