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

/// <summary>Draws a section line: its two ends, the side and depth to look at, and its reference.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a07")]
public sealed class SectionLineCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "SectionLine";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            // Its height and depth come from the points.
            using ObjectPrompt ask = new(doc, ObjectKind.Section, mode, [.. SettingField.Of(ObjectKind.Section).Where(f => f.Key is not ("elevation" or "depth"))]);
            return Draw(ask);
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    private static Result Draw(ObjectPrompt ask)
    {
        (DocumentModel model, PreviewConduit preview, JsonObject settings) = (ask.Model, ask.Preview, ask.Settings);
        Units units = model.Units;
        Guid id = Guid.NewGuid();
        if (Ask(model.Doc, "Start of section line", null, preview, null) is not { } start)
        {
            return Result.Cancel;
        }
        // It is drawn at the height of the construction plane.
        settings["elevation"] = start.Level / units.Scale;
        JsonObject Made(Point3d end, Point3d? towards) =>
            Edits.AddSection(id, units.Metres(start.At), units.Metres(end), towards is { } to ? units.Metres(to) : null, settings);
        if (Ask(model.Doc, "End of section line", start.At, preview, to => preview.Show(Made(to, null), id)) is not { } second)
        {
            return Result.Cancel;
        }
        Point3d end = second.At;
        Vector3d along = new(end.X - start.At.X, end.Y - start.At.Y, 0);
        if (!along.Unitize())
        {
            RhinoApp.WriteLine("The section line is too short.");
            return Result.Failure;
        }
        Point3d middle = new((start.At.X + end.X) / 2, (start.At.Y + end.Y) / 2, start.Level);
        void ShowDepth(Point3d to)
        {
            preview.Show(Made(end, to));
            preview.Measure(middle, to);
        }
        Line across = new(middle, new Vector3d(-along.Y, along.X, 0));
        if (Ask(model.Doc, "Side to look to, as far as you want to see", middle, preview, ShowDepth, across) is not { } side)
        {
            return Result.Cancel;
        }
        JsonObject made = Made(end, side.At);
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
        made = Made(end, side.At);
        made["settings"]!["reference"] = reference == offered ? Typed(settings) ?? offered : reference;
        preview.Clear();
        model.Edit(made);
        model.Doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>Ask for a point. The answer also has the height of its construction plane.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="prompt">What to ask.</param>
    /// <param name="from">The point before it.</param>
    /// <param name="preview">Where to draw.</param>
    /// <param name="show">Draws the section line for a point, when there is one already.</param>
    /// <param name="on">A line to stay on.</param>
    private static (Point3d At, double Level)? Ask(
        RhinoDoc doc, string prompt, Point3d? from, PreviewConduit preview, Action<Point3d>? show, Line? on = null)
    {
        using PreviewGetPoint get = new(prompt, preview, (_, to, _) => show?.Invoke(to));
        if (from is { } start)
        {
            get.SetBasePoint(start, true);
        }
        if (on is { } line)
        {
            get.Constrain(line);
        }
        GetResult result = get.Get();
        preview.Clear();
        return result == GetResult.Point ? (get.Point(), get.PlaneHeight(doc)) : null;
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
