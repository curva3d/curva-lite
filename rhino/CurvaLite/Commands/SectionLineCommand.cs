using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Draws a section line: its style, two or more points (the ones between are jogs), the side and depth to look at, and its
/// reference.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a07")]
public sealed class SectionLineCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "SectionLine";

    /// <summary>Draw section lines. A script does not open windows: everything is asked on the command line.</summary>
    internal static Result Run(RhinoDoc doc, RunMode mode)
    {
        try
        {
            using ObjectPrompt ask = new(doc, ObjectKind.Section, mode);
            return Draw(ask, mode == RunMode.Interactive);
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => Run(doc, mode);

    private static Result Draw(ObjectPrompt ask, bool isInteractive)
    {
        (DocumentModel model, PreviewConduit preview, JsonObject settings) = (ask.Model, ask.Preview, ask.Settings);
        Units units = model.Units;
        Guid id = Guid.NewGuid();
        string styleName = StyleLists.Names(model.Doc, StylesOf.Section)[0];
        if (StyleChoiceWindow.Ask(model.Doc, StylesOf.Section, styleName, isInteractive) is not { } chosen)
        {
            return Result.Cancel;
        }
        styleName = chosen;
        // The window of the style may be chosen again on the command line.
        JsonNode Style() => StyleLists.Find(model.Doc, StylesOf.Section, styleName);
        List<Point3d> points = [];
        double level = 0;
        JsonObject Made(Point3d? cursor, Point3d? towards)
        {
            IEnumerable<Point3d> all = cursor is { } c ? points.Append(c) : points;
            // It is drawn at the height of the construction plane.
            settings["elevation"] = level / units.Scale;
            return SectionEdits.Add(id, [.. all.Select(p => units.Metres(p))], towards is { } to ? units.Metres(to) : null, settings, Style());
        }
        while (true)
        {
            string prompt = points.Count == 0 ? "Start of section line" : points.Count == 1 ? "Next point of section line"
                : "Next point of section line, Enter ends";
            Point3d? from = points.Count > 0 ? points[^1] : null;
            using PreviewGetPoint get = new(prompt, preview, (_, to, _) =>
            {
                if (points.Count > 0)
                {
                    preview.Show(Made(to, null), id);
                }
            });
            if (from is { } last)
            {
                get.SetBasePoint(last, true);
            }
            get.AcceptNothing(points.Count >= 2);
            get.AddOption("Style");
            GetResult result = get.Get();
            preview.Clear();
            if (result == GetResult.Nothing)
            {
                break;
            }
            if (result == GetResult.Option)
            {
                styleName = AskStyle(model.Doc, styleName);
                continue;
            }
            if (result != GetResult.Point)
            {
                return Result.Cancel;
            }
            if (points.Count == 0)
            {
                level = get.PlaneHeight(model.Doc);
            }
            if (points.Count > 0 && get.Point().DistanceTo(points[^1]) < 1e-9)
            {
                if (points.Count == 1)
                {
                    RhinoApp.WriteLine("The section line is too short.");
                    return Result.Failure;
                }
                continue;
            }
            points.Add(get.Point());
        }
        Vector3d along = points[1] - points[0];
        along.Z = 0;
        if (!along.Unitize())
        {
            RhinoApp.WriteLine("The section line is too short.");
            return Result.Failure;
        }
        Point3d middle = new((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2, level);
        void ShowDepth(Point3d to)
        {
            preview.Show(Made(null, to));
            preview.Measure(middle, to);
        }
        Line across = new(middle, new Vector3d(-along.Y, along.X, 0));
        using PreviewGetPoint side = new("Side to look to, as far as you want to see", preview, (_, to, _) => ShowDepth(to));
        side.SetBasePoint(middle, true);
        side.Constrain(across);
        if (side.Get() != GetResult.Point)
        {
            preview.Clear();
            return Result.Cancel;
        }
        preview.Clear();
        JsonObject made = Made(null, side.Point());
        preview.Show(made, id);
        if (preview.Error is { } error)
        {
            RhinoApp.WriteLine(error);
            return Result.Failure;
        }
        string offered = Typed(settings) ?? model.Core.Sections().Next;
        if (AskReference(offered) is not { } reference)
        {
            return Result.Cancel;
        }
        // The window may have changed during that question too.
        made = Made(null, side.Point());
        made["settings"]!["reference"] = reference == offered ? Typed(settings) ?? offered : reference;
        preview.Clear();
        model.Edit(made);
        model.Doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>Choose a style on the command line, by its name.</summary>
    private static string AskStyle(RhinoDoc doc, string current)
    {
        string[] names = StyleLists.Names(doc, StylesOf.Section);
        using GetString get = new();
        get.SetCommandPrompt("Style");
        get.SetDefaultString(current);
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
        if (typed is null)
        {
            return current;
        }
        string? found = names.FirstOrDefault(n => SettingField.Means(typed, n));
        if (found is null)
        {
            RhinoApp.WriteLine($"There is no style “{typed}”.");
        }
        return found ?? current;
    }

    /// <summary>The reference that the user typed in the window, or null.</summary>
    private static string? Typed(JsonObject settings) =>
        settings["reference"]?.GetValue<string>().Trim() is { Length: > 0 } reference ? reference : null;

    /// <summary>The text at the ends, or null when the user stops.</summary>
    private static string? AskReference(string next)
    {
        using GetString get = new();
        get.SetCommandPrompt("Reference");
        get.SetDefaultString(next);
        get.AcceptNothing(true);
        return get.GetLiteralString() switch
        {
            GetResult.String when get.StringResult().Trim() is { Length: > 0 } typed => typed,
            GetResult.String or GetResult.Nothing => next,
            _ => null,
        };
    }
}
