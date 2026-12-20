using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Divides walls, curtain walls, beams, railings and slabs at points, or where curves cross them in the view.</summary>
[System.Runtime.InteropServices.Guid("9744151e-d971-4130-99e1-4d4347724a20")]
public sealed class SplitObjectsCommand : Command
{
    private const string PointOption = "Point";

    /// <inheritdoc/>
    public override string EnglishName => "SplitObjects";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid[] objects = ToolPicking.Objects(doc, "Select objects to split", k => ToolPicking.HasPath(k) || k == ObjectKind.Slab);
        if (objects.Length == 0 || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        List<Curve> curves = [];
        List<Point3d> points = [];
        if (!Ask(doc, objects, curves, points))
        {
            return Result.Cancel;
        }
        JsonObject[] edits = [.. objects.SelectMany(id => Edit(doc, model, id, curves, points, objects.Length == 1))];
        if (edits.Length == 0)
        {
            RhinoApp.WriteLine("Nothing was divided: nothing crosses the objects as seen in this view.");
            return Result.Nothing;
        }
        model.Edit(edits);
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>Ask for curves, or for points after the option <c>Point</c>.</summary>
    private static bool Ask(RhinoDoc doc, Guid[] objects, List<Curve> curves, List<Point3d> points)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.Curve, SubObjectSelect = false };
        get.SetCommandPrompt("Select curves to split with");
        get.AddOption(PointOption);
        // What was selected before is the objects, not the cutters.
        get.EnablePreSelect(false, true);
        GetResult result = get.GetMultiple(1, 0);
        if (result == GetResult.Option)
        {
            return AskPoints(doc, objects, points);
        }
        if (result != GetResult.Object)
        {
            return false;
        }
        curves.AddRange(get.Objects().Select(o => o.Curve()).OfType<Curve>());
        return true;
    }

    private static bool AskPoints(RhinoDoc doc, Guid[] objects, List<Point3d> points)
    {
        while (true)
        {
            using GetPoint get = new();
            get.SetCommandPrompt(points.Count == 0 ? "Point on the path" : "Next point on the path (Enter to end)");
            get.AcceptNothing(true);
            GetResult result = get.Get();
            if (result == GetResult.Point)
            {
                points.Add(get.Point());
                continue;
            }
            return result == GetResult.Nothing && points.Count > 0;
        }
    }

    private static IEnumerable<JsonObject> Edit(
        RhinoDoc doc, DocumentModel model, Guid id, List<Curve> curves, List<Point3d> points, bool isAlone)
    {
        Units units = model.Units;
        if (model.Get(id) is { Kind: ObjectKind.Slab })
        {
            return curves.Count > 0 ? SlabEdit(model, id, curves[0]) : [];
        }
        if (ToolPicking.PathOf(model, id) is not { } path)
        {
            return [];
        }
        double near = 0.01 * units.Scale;
        IEnumerable<Point3d> at = curves.Count > 0 ? [.. curves.SelectMany(c => Crossings(doc, path, c))]
            : points.Where(p => isAlone || path.ClosestPoint(p, out double t) && path.PointAt(t).DistanceTo(p) <= near);
        double[][] flat = [.. at.Select(units.Metres)];
        return flat.Length == 0 ? [] : [ToolEdits.Split(id, flat, flat.Select(_ => Guid.NewGuid()))];
    }

    /// <summary>The points of a path where a curve seems to cross it in the active view.</summary>
    private static IEnumerable<Point3d> Crossings(RhinoDoc doc, Curve path, Curve cutter)
    {
        Vector3d way = doc.Views.ActiveView?.ActiveViewport.CameraDirection ?? -Vector3d.ZAxis;
        Plane plane = new(Point3d.Origin, way);
        Curve? flatPath = Curve.ProjectToPlane(path, plane), flatCutter = Curve.ProjectToPlane(cutter, plane);
        if (flatPath is null || flatCutter is null)
        {
            return [];
        }
        double tolerance = doc.ModelAbsoluteTolerance;
        CurveIntersections? found = Intersection.CurveCurve(flatPath, flatCutter, tolerance, tolerance);
        // A projected path keeps its parameters.
        return found is null ? [] : [.. found.Where(e => e.IsPoint).Select(e => path.PointAt(e.ParameterA))];
    }

    private static IEnumerable<JsonObject> SlabEdit(DocumentModel model, Guid id, Curve cutter)
    {
        Units units = model.Units;
        // The slab has straight edges, so it is cut along the straight pieces of the curve, in full. A real curve would have to
        // be cut elsewhere than it was drawn.
        if (!cutter.TryGetPolyline(out Polyline line) || line.Count < 2)
        {
            RhinoApp.WriteLine("A curve cannot cut a slab yet: slabs have straight edges, and a curved cut waits on OPO (issue 70). Use a polyline.");
            return [];
        }
        return [ToolEdits.SplitSlab(id, line.Select(units.Metres), Guid.NewGuid())];
    }
}
