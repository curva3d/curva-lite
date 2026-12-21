using CurvaLite.Drawings;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Dwg;

/// <summary>
/// What is flat already: plan and section drawings, spaces and tags, and hatches and texts that lie on their own in the model.
/// They have no hidden lines to work out, so they go as they are, placed as the view of the detail sees them.
/// </summary>
internal static class DwgFlat
{
    /// <summary>Whether an object is shown as it is, and not through the hidden line drawing.</summary>
    internal static bool Is(RhinoObject item) => item switch
    {
        InstanceObject => DrawingRecord.Read(item) is not null || ObjectRecord.Read(item)?.Kind is ObjectKind.Tag or ObjectKind.Space,
        _ => item.Geometry is Hatch or AnnotationBase,
    };

    /// <summary>The pieces of the flat objects, for a detail that has this edge. A detail without an edge shows them whole.</summary>
    internal static IEnumerable<DwgPiece> Of(RhinoDoc doc, IEnumerable<RhinoObject> items, Transform toFlat, BoundingBox? window)
    {
        foreach (RhinoObject item in items.Where(Is))
        {
            if (item is InstanceObject block)
            {
                foreach (RhinoObject part in PartLooks.Shown(block).Where(p => p.Geometry is not null))
                {
                    foreach (DwgPiece piece in Place(doc, part.Geometry, part.Attributes, block.InstanceXform, toFlat, window))
                    {
                        yield return piece;
                    }
                }
            }
            else
            {
                foreach (DwgPiece piece in Place(doc, item.Geometry, item.Attributes, Transform.Identity, toFlat, window))
                {
                    yield return piece;
                }
            }
        }
    }

    private static IEnumerable<DwgPiece> Place(RhinoDoc doc, GeometryBase geometry, ObjectAttributes attributes, Transform place, Transform toFlat, BoundingBox? window)
    {
        GeometryBase copy = geometry.Duplicate();
        if (!copy.Transform(place) || !copy.Transform(toFlat))
        {
            yield break;
        }
        // A hatch cannot be squashed like a curve: it is moved down to the flat plane instead.
        if (copy is Hatch lifted && Math.Abs(lifted.Plane.OriginZ) > 1e-12)
        {
            copy.Transform(Transform.Translation(0, 0, -lifted.Plane.OriginZ));
        }
        BoundingBox box = copy.GetBoundingBox(true);
        if (window is { } edge && !DwgClip.Meets(box, edge))
        {
            yield break;
        }
        bool isInside = window is not { } w || DwgClip.IsInside(box, w);
        switch (copy)
        {
            case Curve curve:
                curve.Transform(Transform.PlanarProjection(Plane.WorldXY));
                foreach (Curve piece in isInside ? [curve] : DwgClip.Curve(curve, window!.Value, doc.ModelAbsoluteTolerance))
                {
                    yield return new DwgPiece(piece, attributes);
                }
                break;
            case Hatch hatch:
                foreach (Hatch piece in isInside ? [hatch] : Cut(hatch, window!.Value, doc.ModelAbsoluteTolerance))
                {
                    yield return new DwgPiece(piece, attributes, null, false, PatternName(doc, piece.PatternIndex));
                }
                break;
            default:
                // A text stays whole or goes: its middle decides.
                if (isInside || DwgClip.Contains(window!.Value, box.Center, 0))
                {
                    yield return new DwgPiece(copy, attributes);
                }
                break;
        }
    }

    /// <summary>The part of a hatch inside the window, made again with the same pattern.</summary>
    private static IEnumerable<Hatch> Cut(Hatch hatch, BoundingBox window, double tolerance)
    {
        List<Curve> loops = [];
        foreach (Curve loop in (hatch.Get3dCurves(true) ?? []).Concat(hatch.Get3dCurves(false) ?? []))
        {
            Polyline? line = loop.TryGetPolyline(out Polyline whole) ? whole : loop.ToPolyline(0, 0, 0.01, 0, 0, tolerance, 0, 0, true)?.ToPolyline();
            if (line is not null && DwgClip.Polygon(line, window) is { } inside)
            {
                loops.Add(new PolylineCurve(inside));
            }
        }
        return loops.Count == 0 ? [] : Hatch.Create(loops, hatch.PatternIndex, hatch.PatternRotation, hatch.PatternScale, tolerance) ?? [];
    }

    private static string? PatternName(RhinoDoc doc, int index) => index >= 0 && index < doc.HatchPatterns.Count ? doc.HatchPatterns[index].Name : null;
}
