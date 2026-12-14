using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Makes a flat drawing of the floor plan of a level.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0c")]
public sealed class PlanDrawingCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "PlanDrawing";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        (string Value, string Label)[] levels = SettingField.Levels(doc);
        // The level that the view works on is the likely one.
        Guid level = (doc.Views.ActiveView is { } view ? LevelViews.Current(doc, view.ActiveViewport)?.Id : null)
            ?? Guid.Parse(levels[0].Value);
        if (AskCorner(doc, levels, ref level) is not { } first || LevelStore.Of(doc).Place(level) is not { } place)
        {
            return Result.Cancel;
        }
        Units units = Units.Of(doc);
        Point3d from = new(first.X, first.Y, place.Z * units.Scale);
        using PreviewConduit preview = new(doc);
        using PreviewGetPoint get = new("Opposite corner of the area", preview, (_, to, _) => preview.Show(Edges(from, to)));
        if (get.Get() != GetResult.Point)
        {
            return Result.Cancel;
        }
        preview.Clear();
        return DrawingPrompts.Finish(doc, DrawingEdits.NewPlan(level, units.Metres(from), units.Metres(get.Point())));
    });

    /// <summary>The edge of an area between two corners, at the height of the first.</summary>
    private static Line[] Edges(Point3d a, Point3d b) =>
        new Polyline([a, new Point3d(b.X, a.Y, a.Z), new Point3d(b.X, b.Y, a.Z), new Point3d(a.X, b.Y, a.Z), a]).GetSegments();

    private static Point3d? AskCorner(RhinoDoc doc, (string Value, string Label)[] levels, ref Guid level)
    {
        while (true)
        {
            string chosen = level.ToString();
            using GetPoint get = new();
            get.SetCommandPrompt("First corner of the area to draw");
            get.AddOption("Level", SettingField.AsOption(levels.FirstOrDefault(l => l.Value == chosen).Label ?? ""));
            switch (get.Get())
            {
                case GetResult.Point:
                    return get.Point();
                case GetResult.Option:
                    level = AskLevel(levels, SettingPrompt.Typed(get)) ?? level;
                    break;
                default:
                    return null;
            }
        }
    }

    /// <summary>Find a level by the name that was typed, or ask for one. Null keeps the one that is chosen.</summary>
    private static Guid? AskLevel((string Value, string Label)[] levels, string? typed)
    {
        typed ??= AskName(levels);
        if (typed is null)
        {
            return null;
        }
        string? found = levels.FirstOrDefault(l => SettingField.Means(typed, l.Label)).Value;
        if (found is null)
        {
            RhinoApp.WriteLine($"There is no level “{typed}”.");
            return null;
        }
        return Guid.Parse(found);
    }

    private static string? AskName((string Value, string Label)[] levels)
    {
        using GetString get = new();
        get.SetCommandPrompt("Level");
        get.AcceptNothing(true);
        foreach (string name in levels.Select(l => SettingField.AsOption(l.Label)).Distinct().Where(CommandLineOption.IsValidOptionName))
        {
            get.AddOption(name);
        }
        return get.Get() switch
        {
            GetResult.String => get.StringResult(),
            GetResult.Option => get.Option().EnglishName,
            _ => null,
        };
    }
}
