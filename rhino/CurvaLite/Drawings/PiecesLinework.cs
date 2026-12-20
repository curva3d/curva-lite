using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// The lines of a section line with jogs. Each piece cuts the model along itself, and the pieces stand side by side as the
/// first piece sees them, not unfolded: a piece that is turned from the first is shortened by the cosine of its angle.
/// </summary>
internal sealed class PiecesLinework
{
    private readonly List<(Linework Lines, Transform Place)> pieces = [];

    public PiecesLinework(RhinoDoc doc, DrawingView view, DrawingContent content)
    {
        double unit = Units.Of(doc).Scale;
        double[] looks = view.Cut.Keeps;
        foreach (DrawingPlane[] piece in view.Pieces)
        {
            // The viewer looks along the line of the first piece, so the frame of a piece has its normal towards the viewer.
            DrawingPlane left = piece[2], right = piece[3];
            double[] along = left.Keeps;
            if ((along[1] * looks[0]) - (along[0] * looks[1]) > 0)
            {
                // The path goes the other way round: this piece's left end is the other one.
                (left, right) = (right, left);
                along = left.Keeps;
            }
            double[] z = [along[1], -along[0]];
            double cos = (along[0] * view.XAxis[0]) + (along[1] * view.XAxis[1]);
            if (cos < 1e-6)
            {
                continue;
            }
            double far = ((piece[1].Point[0] - left.Point[0]) * z[0]) + ((piece[1].Point[1] - left.Point[1]) * z[1]);
            double length = Math.Sqrt(Math.Pow(right.Point[0] - left.Point[0], 2) + Math.Pow(right.Point[1] - left.Point[1], 2));
            double start = ((left.Point[0] - view.Origin[0]) * view.XAxis[0]) + ((left.Point[1] - view.Origin[1]) * view.XAxis[1]);
            double[] origin = [left.Point[0], left.Point[1], view.Origin[2]];
            DrawingView own = view with
            {
                Origin = origin,
                XAxis = [along[0], along[1], 0],
                Cut = new DrawingPlane(origin, [z[0] * -1, z[1] * -1, 0]),
                Depth = new DrawingPlane([origin[0] + (z[0] * far), origin[1] + (z[1] * far), origin[2]], [z[0], z[1], 0]),
                Width = length,
                Pieces = [],
            };
            Transform place = Transform.Translation(start * unit, 0, 0) * Transform.Scale(Plane.WorldXY, cos, 1, 1);
            pieces.Add((new Linework(doc, own, content), place));
        }
    }

    /// <summary>All parts of all pieces. Null when it was stopped.</summary>
    public DrawnPart[]? Make(CancellationToken stop)
    {
        List<DrawnPart> all = [];
        foreach ((Linework lines, Transform place) in pieces)
        {
            if (lines.Make(stop) is not { } parts)
            {
                return null;
            }
            foreach (DrawnPart part in parts)
            {
                GeometryBase shape = part.Geometry;
                if (!shape.Transform(place))
                {
                    continue;
                }
                all.Add(part);
            }
        }
        return [.. all];
    }
}
