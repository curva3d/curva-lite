using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Gives a window style a shape from a closed upright curve with straight sides, or the rectangle again. Windows of the style
/// take the shape at their own size.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a7b")]
public sealed class WindowShapeCommand : Command
{
    private const string Rectangle = "Rectangle";

    /// <inheritdoc/>
    public override string EnglishName => "WindowShape";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        WindowStyle[] styles = [.. model.StylesOf(ObjectKind.Window).Styles.OfType<WindowStyle>()];
        using GetOption options = new();
        options.SetCommandPrompt("Style to give a shape");
        Dictionary<int, WindowStyle> byIndex = styles.ToDictionary(s => options.AddOption(s.Name.Replace(' ', '_')));
        if (options.Get() != GetResult.Option || !byIndex.TryGetValue(options.OptionIndex(), out WindowStyle? style))
        {
            return Result.Cancel;
        }
        using GetObject get = new() { GeometryFilter = ObjectType.Curve, SubObjectSelect = false };
        get.SetCommandPrompt($"Closed curve for the shape of {style.Name}, or Enter for a rectangle");
        get.AcceptNothing(true);
        get.EnablePreSelect(true, true);
        GetResult answer = get.Get();
        if (answer == GetResult.Cancel)
        {
            return Result.Cancel;
        }
        double[][]? shape = null;
        if (answer == GetResult.Object)
        {
            if (get.Object(0).Curve() is not { IsClosed: true } curve || !curve.TryGetPolyline(out Polyline line))
            {
                RhinoApp.WriteLine("Only a closed curve with straight sides can be the shape of a window.");
                return Result.Failure;
            }
            // The curve is upright: its width runs along the way it goes, so the shape is read across and up.
            shape = ShapeOf(model, line);
        }
        model.Edit([Edits.ChangeStyle(style.Name, style with { Shape = shape }, ObjectKind.Window)]);
        return Result.Success;
    });

    /// <summary>The corners of an upright curve across and up, in metres. The core puts them in place.</summary>
    private static double[][] ShapeOf(DocumentModel model, Polyline line)
    {
        Point3d first = line[0];
        Vector3d way = Vector3d.Unset;
        foreach (Point3d p in line)
        {
            Vector3d v = new(p.X - first.X, p.Y - first.Y, 0);
            if (v.Unitize())
            {
                way = v;
                break;
            }
        }
        if (!way.IsValid)
        {
            way = Vector3d.XAxis;
        }
        return [.. line.Select(p => new[] { ((p.X - first.X) * way.X + (p.Y - first.Y) * way.Y) / model.Units.Scale, p.Z / model.Units.Scale })];
    }
}
