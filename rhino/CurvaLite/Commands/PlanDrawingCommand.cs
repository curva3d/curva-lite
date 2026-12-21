using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Makes a flat drawing of the floor plan or the ceiling plan of a level. The area is a rectangle (two corners), the points
/// of a polygon, or a closed flat curve.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0c")]
public sealed class PlanDrawingCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "PlanDrawing";

    /// <summary>The levels panel sets this before it starts the command, so that a ceiling plan is the first choice. The command takes it once.</summary>
    internal static bool StartAsCeiling { get; set; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        (string Value, string Label)[] levels = SettingField.Levels(doc);
        // The level that the view works on is the likely one.
        Guid level = (doc.Views.ActiveView is { } view ? LevelViews.Current(doc, view.ActiveViewport)?.Id : null)
            ?? Guid.Parse(levels[0].Value);
        DrawingOptions options = new(doc, StylesOf.Plan);
        if (StartAsCeiling)
        {
            options.StartAsCeiling();
            StartAsCeiling = false;
        }
        if (!options.AskWindow(mode == RunMode.Interactive))
        {
            return Result.Cancel;
        }
        Units units = Units.Of(doc);
        while (true)
        {
            using GetPoint get = new();
            get.SetCommandPrompt("First corner of the area to draw");
            get.AddOption("Level", SettingField.AsOption(levels.FirstOrDefault(l => l.Value == level.ToString()).Label ?? ""));
            get.AddOption("FromCurve");
            get.AddOption("Points");
            options.AddTo(get);
            switch (get.Get())
            {
                case GetResult.Point:
                    return LevelStore.Of(doc).Place(level) is { } place ? Rectangle(doc, options, level, get.Point(), place.Z * units.Scale) : Result.Cancel;
                case GetResult.Option:
                    string chosen = get.Option().EnglishName;
                    if (chosen == "Level")
                    {
                        level = AskLevel(levels, SettingPrompt.Typed(get)) ?? level;
                    }
                    else if (chosen == "FromCurve")
                    {
                        return FromCurve(doc, options, level);
                    }
                    else if (chosen == "Points")
                    {
                        return FromPoints(doc, options, level);
                    }
                    else
                    {
                        options.Handle(chosen);
                    }
                    break;
                default:
                    return Result.Cancel;
            }
        }
    });

    private static Result Rectangle(RhinoDoc doc, DrawingOptions options, Guid level, Point3d first, double z)
    {
        Units units = Units.Of(doc);
        Point3d from = new(first.X, first.Y, z);
        using PreviewConduit preview = new(doc);
        using PreviewGetPoint get = new("Opposite corner of the area", preview, (_, to, _) => preview.Show(Edges(from, to)));
        if (get.Get() != GetResult.Point)
        {
            return Result.Cancel;
        }
        preview.Clear();
        return DrawingPrompts.Finish(doc, DrawingEdits.NewPlan(level, units.Metres(from), units.Metres(get.Point()), null, options.Settings()));
    }

    /// <summary>A closed flat curve is the edge of the area.</summary>
    private static Result FromCurve(RhinoDoc doc, DrawingOptions options, Guid level)
    {
        using GetObject pick = new() { GeometryFilter = ObjectType.Curve, SubObjectSelect = false };
        pick.SetCommandPrompt("Closed flat curve for the area");
        pick.SetCustomGeometryFilter((item, _, _) => item is CurveObject { CurveGeometry: { IsClosed: true } curve } && curve.IsPlanar());
        if (pick.Get() != GetResult.Object)
        {
            return Result.Cancel;
        }
        Curve curve = pick.Object(0).Curve()!;
        if (!curve.TryGetPolyline(out Polyline line))
        {
            line = curve.ToPolyline(0, 0, RhinoMath.ToRadians(5), 0, 0, doc.ModelAbsoluteTolerance, 0, 0, true)?.ToPolyline() ?? [];
        }
        if (line.Count < 4)
        {
            RhinoApp.WriteLine("The curve is too simple to be an area.");
            return Result.Failure;
        }
        return Finish(doc, options, level, [.. line.Take(line.Count - 1)]);
    }

    /// <summary>The points of a polygon, until Enter.</summary>
    private static Result FromPoints(RhinoDoc doc, DrawingOptions options, Guid level)
    {
        List<Point3d> points = [];
        using PreviewConduit preview = new(doc);
        while (true)
        {
            using PreviewGetPoint get = new(points.Count < 3 ? "Next point of the area" : "Next point of the area, Enter closes it", preview, (_, to, _) =>
                preview.Show(new Polyline([.. points, to, points.Count > 0 ? points[0] : to]).GetSegments()));
            get.AcceptNothing(points.Count >= 3);
            GetResult result = get.Get();
            if (result == GetResult.Nothing)
            {
                preview.Clear();
                return Finish(doc, options, level, points);
            }
            if (result != GetResult.Point)
            {
                return Result.Cancel;
            }
            points.Add(get.Point());
        }
    }

    private static Result Finish(RhinoDoc doc, DrawingOptions options, Guid level, List<Point3d> corners)
    {
        Units units = Units.Of(doc);
        double[][] outline = [.. corners.Select(p => units.Metres(p))];
        double[] low = [outline.Min(p => p[0]), outline.Min(p => p[1])], high = [outline.Max(p => p[0]), outline.Max(p => p[1])];
        return DrawingPrompts.Finish(doc, DrawingEdits.NewPlan(level, low, high, outline, options.Settings()));
    }

    /// <summary>The edge of an area between two corners, at the height of the first.</summary>
    private static Line[] Edges(Point3d a, Point3d b) =>
        new Polyline([a, new Point3d(b.X, a.Y, a.Z), new Point3d(b.X, b.Y, a.Z), new Point3d(a.X, b.Y, a.Z), a]).GetSegments();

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
