using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Gives a style of windows or of openings a shape from a closed upright curve with straight sides, or the rectangle again. What
/// has the style takes the shape at its own size.
/// </summary>
public abstract class StyleShapeCommand : Command
{
    private protected abstract ObjectKind Kind { get; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        IStyle[] styles = [.. model.StylesOf(Kind).Styles];
        using GetOption options = new();
        options.SetCommandPrompt("Style to give a shape");
        Dictionary<int, IStyle> byIndex = styles.ToDictionary(s => options.AddOption(s.Name.Replace(' ', '_')));
        if (options.Get() != GetResult.Option || !byIndex.TryGetValue(options.OptionIndex(), out IStyle? style))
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
                RhinoApp.WriteLine("Only a closed curve with straight sides can be a shape.");
                return Result.Failure;
            }
            shape = ShapeOf(model, line);
        }
        model.Edit([Edits.ChangeStyle(style.Name, WithShape(style, shape), Kind)]);
        return Result.Success;
    });

    private static IStyle WithShape(IStyle style, double[][]? shape) => style switch
    {
        WindowStyle window => window with { Shape = shape },
        OpeningStyle opening => opening with { Shape = shape },
        _ => style,
    };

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
        return [.. line.Select(p => new[] { (((p.X - first.X) * way.X) + ((p.Y - first.Y) * way.Y)) / model.Units.Scale, p.Z / model.Units.Scale })];
    }
}

/// <summary>Gives a window style the shape of a closed curve.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a7b")]
public sealed class WindowShapeCommand : StyleShapeCommand
{
    private protected override ObjectKind Kind => ObjectKind.Window;

    /// <inheritdoc/>
    public override string EnglishName => "WindowShape";
}

/// <summary>Gives an opening style the shape of a closed curve.</summary>
[System.Runtime.InteropServices.Guid("9b3f6a28-5c1e-4d7a-b2f4-7e8d1c0a6b04")]
public sealed class OpeningShapeCommand : StyleShapeCommand
{
    private protected override ObjectKind Kind => ObjectKind.Opening;

    /// <inheritdoc/>
    public override string EnglishName => "OpeningShape";
}
