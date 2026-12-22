using CurvaLite.Drawings;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Dwg;

/// <summary>A flat piece of the drawing with the attributes that its object had in the model.</summary>
/// <param name="Geometry">Its shape, in the flat plane.</param>
/// <param name="Attributes">What its object had in the model.</param>
/// <param name="Dashes">The line type that it has instead of its own: Dashed or DashDot. Null for the own.</param>
/// <param name="Solid">Whether it is a hatch that fills completely.</param>
/// <param name="Pattern">The name of the pattern of a hatch of the model. Null for the others.</param>
internal sealed record DwgPiece(GeometryBase Geometry, ObjectAttributes Attributes, string? Dashes = null, bool Solid = false, string? Pattern = null);

/// <summary>What a detail shows, flat: its pieces, and its edge when it has one.</summary>
internal sealed record DwgDetail(List<DwgPiece> Pieces, BoundingBox? Window, string Info = "");

/// <summary>
/// The lines of a detail, from Rhino's hidden line drawing: hidden lines are left out, and each line stops at the edge of the
/// detail. Where the view has a cut plane or a live section the cut faces get an outline and a hatch. Everything lies flat on the
/// view plane of the detail, at the size it has in the model.
/// </summary>
internal static class DwgDetailLines
{
    /// <summary>The flat content of a detail. A perspective detail has no edge, and its lines are as the view sees them.</summary>
    /// <exception cref="OperationCanceledException">Esc was pressed.</exception>
    internal static DwgDetail Of(RhinoDoc source, DetailViewObject detail, EscapeWatch? watch)
    {
        RhinoViewport view = detail.Viewport;
        double tolerance = source.ModelAbsoluteTolerance;
        Piece[]? pieces = SeenSpace.In(source, view);
        RhinoObject[] items = [.. Visible(source, view, pieces)];
        Dictionary<Guid, ObjectAttributes> sources = [];
        HiddenLineDrawingParameters parameters = Parameters(view, tolerance, pieces is null ? [] : SeenSpace.Around(pieces));
        // The drawing also gives the way to the flat plane. A point makes sure that there is a drawing when only flat things are shown.
        parameters.AddGeometry(new Point(Point3d.Origin), Guid.Empty);
        foreach (RhinoObject item in items.Where(i => !DwgFlat.Is(i)))
        {
            foreach (Leaf leaf in DrawingSources.Leaves(item).Where(l => !Display.PlanOnlyParts.LeftOut(l.Part, LevelViews.IsPlan(view))))
            {
                GeometryBase placed = leaf.Geometry is SubD smooth ? smooth.ToBrep() : leaf.Geometry.Duplicate();
                placed.Transform(leaf.Place);
                if (parameters.AddGeometry(placed, item.Id, false))
                {
                    sources[item.Id] = item.Attributes;
                }
            }
        }
        using HiddenLineDrawing? drawing = watch is null
            ? HiddenLineDrawing.Compute(parameters, false, null, CancellationToken.None)
            : watch.Wait(token => HiddenLineDrawing.Compute(parameters, false, null, token));
        if (drawing is null)
        {
            return new DwgDetail([], null);
        }
        Transform toFlat = drawing.WorldToHiddenLine;
        BoundingBox? window = Window(view, toFlat);
        List<DwgPiece> found = [];
        foreach (HiddenLineDrawingSegment segment in drawing.Segments)
        {
            if (segment.SegmentVisibility != HiddenLineDrawingSegment.Visibility.Visible || segment.CurveGeometry is not { } curve
                || segment.ParentCurve.SourceObject.Tag is not Guid id || !sources.TryGetValue(id, out ObjectAttributes? attributes))
            {
                continue;
            }
            Curve flat = curve.DuplicateCurve();
            flat.Transform(Transform.PlanarProjection(Plane.WorldXY));
            found.AddRange((window is { } edge ? DwgClip.Curve(flat, edge, tolerance) : [flat]).Select(c => new DwgPiece(c, attributes)));
        }
        found.AddRange(DwgFlat.Of(source, items, toFlat, window));
        if (window is { } cutWindow && pieces is { Length: > 0 })
        {
            found.AddRange(DwgCuts.Of(source, view, items, pieces, toFlat, cutWindow));
        }
        string info = $"{items.Length} objects shown, {items.Count(DwgFlat.Is)} flat, window {window}, pieces {found.Count}";
        return new DwgDetail(found, window, info);
    }

    /// <summary>The objects a detail shows: normal, not hidden, in the model, on layers that are on in the detail, and in its cut.</summary>
    private static IEnumerable<RhinoObject> Visible(RhinoDoc source, RhinoViewport view, Piece[]? pieces) =>
        source.Objects.GetObjectList(new ObjectEnumeratorSettings
        {
            NormalObjects = true,
            LockedObjects = true,
            HiddenObjects = false,
            ObjectTypeFilter = ObjectType.Curve | ObjectType.Surface | ObjectType.Brep | ObjectType.Extrusion | ObjectType.Mesh
                | ObjectType.SubD | ObjectType.InstanceReference | ObjectType.Hatch | ObjectType.Annotation,
        }).Where(i => i.Attributes.Space == ActiveSpace.ModelSpace && source.Layers[i.Attributes.LayerIndex].PerViewportIsVisible(view.Id)
            && (pieces is null || SeenSpace.Of(i, view, pieces).Length > 0));

    /// <summary>
    /// The settings of the drawing. A plane takes away what its normal points to. Rhino leaves gaps where an edge lies in the cut,
    /// and it loses lines that lie at the far limit, so the cut is moved in and the other limits out.
    /// </summary>
    private static HiddenLineDrawingParameters Parameters(RhinoViewport view, double tolerance, Limit[] around)
    {
        HiddenLineDrawingParameters parameters = new()
        {
            AbsoluteTolerance = tolerance,
            IncludeHiddenCurves = false,
            IncludeTangentEdges = true,
            IncludeTangentSeams = false,
            Flatten = true,
        };
        parameters.SetViewport(view);
        foreach (Limit limit in around)
        {
            Vector3d away = limit.HasBorder ? -limit.Keeps * tolerance : limit.Keeps * (3 * tolerance);
            parameters.AddClippingPlane(new Plane(limit.Point + away, -limit.Keeps));
        }
        return parameters;
    }

    /// <summary>The window of a parallel detail in the flat plane: where the view puts the corners of its frustum. Null for perspective.</summary>
    private static BoundingBox? Window(RhinoViewport view, Transform toFlat)
    {
        if (!view.IsParallelProjection || !view.GetFrustum(out double left, out double right, out double bottom, out double top, out _, out _))
        {
            return null;
        }
        Point3d camera = view.CameraLocation;
        BoundingBox box = BoundingBox.Empty;
        foreach ((double x, double y) in new[] { (left, bottom), (right, bottom), (right, top), (left, top) })
        {
            Point3d corner = camera + (view.CameraX * x) + (view.CameraY * y);
            corner.Transform(toFlat);
            box.Union(new Point3d(corner.X, corner.Y, 0));
        }
        return box;
    }
}
