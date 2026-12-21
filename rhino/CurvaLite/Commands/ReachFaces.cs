using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// The level faces of plain Rhino surfaces and solids that walls, columns and curtain walls reach, as far as a straight top
/// allows. A face that slopes or is curved waits on OPO. The core keeps the faces it was told, and is told again here when the
/// object changes or goes.
/// </summary>
internal static class ReachFaces
{
    private const double Level = 1e-6;

    /// <summary>Whether this can be reached as a plain surface or solid.</summary>
    public static bool IsPlain(RhinoObject item) => item.ObjectType is ObjectType.Brep or ObjectType.Surface or ObjectType.Extrusion
        && ObjectRecord.Read(item) is null;

    /// <summary>
    /// The level faces of an object that an end can reach: of a solid the undersides for <c>top</c> and the tops for
    /// <c>bottom</c>, of an open surface its face either way.
    /// </summary>
    public static ReachFace[] Of(RhinoObject item, string side, Units units, double tolerance)
    {
        Brep? brep = item.Geometry switch
        {
            Brep b => b,
            Extrusion e => e.ToBrep(),
            Surface s => s.ToBrep(),
            _ => null,
        };
        if (brep is null)
        {
            return [];
        }
        bool isSolid = brep.IsSolid;
        List<ReachFace> found = [];
        foreach (BrepFace face in brep.Faces)
        {
            if (!face.TryGetPlane(out Plane plane, tolerance) || Math.Abs(Math.Abs(plane.Normal.Z) - 1) > Level)
            {
                continue;
            }
            Vector3d normal = face.NormalAt(face.Domain(0).Mid, face.Domain(1).Mid);
            // Seen from outside, the underside of a solid looks down.
            if (isSolid && (side == "top") != (normal.Z < 0))
            {
                continue;
            }
            double[][]? boundary = Outline(face.OuterLoop, units, tolerance);
            double[][][] holes = [.. face.Loops.Where(l => l.LoopType == BrepLoopType.Inner).Select(l => Outline(l, units, tolerance)).OfType<double[][]>()];
            if (boundary is not null)
            {
                found.Add(new ReachFace(item.Id, side, plane.OriginZ / units.Scale, boundary, holes));
            }
        }
        return [.. found];
    }

    private static double[][]? Outline(BrepLoop loop, Units units, double tolerance)
    {
        Curve? curve = loop.To3dCurve();
        if (curve?.ToPolyline(tolerance, 0.1, 0, 0) is not { } line || !line.TryGetPolyline(out Polyline polyline) || polyline.Count < 4)
        {
            return null;
        }
        // The last point repeats the first.
        return [.. polyline.Take(polyline.Count - 1).Select(p => new[] { p.X / units.Scale, p.Y / units.Scale })];
    }

    /// <summary>What is saved of the faces of one object, as text that is the same for the same faces.</summary>
    internal static string Canon(IEnumerable<ReachFace> faces) => string.Join(";", faces.Select(f =>
        $"{f.Side}|{Round(f.Z)}|{string.Join(",", f.Boundary.Select(p => $"{Round(p[0])} {Round(p[1])}"))}|{f.Holes.Length}")
        .OrderBy(s => s, StringComparer.Ordinal));

    private static string Round(double v) => Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>Look at the objects that things reach again. Tell the core about the ones that moved, changed or went.</summary>
    public static void Refresh(DocumentModel model)
    {
        Dictionary<Guid, List<(string Side, ReachFace Face)>> kept = [];
        foreach (Tracked tracked in model.Objects.Values.Where(t => t.Kind is ObjectKind.Wall or ObjectKind.CurtainWall or ObjectKind.Column))
        {
            if (!tracked.Record.Text.Contains("\"faces\"", StringComparison.Ordinal)
                || JsonNode.Parse(tracked.Record.Text)?["extended"]?["faces"] is not JsonArray list)
            {
                continue;
            }
            foreach (JsonNode? node in list)
            {
                if (node is not null && Read(node) is { } face)
                {
                    kept.TryAdd(face.Object, []);
                    kept[face.Object].Add((face.Side, face));
                }
            }
        }
        if (kept.Count == 0)
        {
            return;
        }
        Units units = model.Units;
        List<Guid> changed = [];
        List<ReachFace> now = [];
        foreach ((Guid id, List<(string Side, ReachFace Face)> was) in kept)
        {
            RhinoObject? item = model.Doc.Objects.FindId(id);
            ReachFace[] faces = item is null || item.IsDeleted
                ? []
                : [.. was.Select(w => w.Side).Distinct().SelectMany(side => Of(item, side, units, model.Doc.ModelAbsoluteTolerance))];
            // Several things can reach one object, so what was kept is counted once.
            string before = Canon(was.Select(w => w.Face).DistinctBy(f => Canon([f])));
            if (before != Canon(faces))
            {
                changed.Add(id);
                now.AddRange(faces);
            }
        }
        if (changed.Count > 0)
        {
            model.Edit(ToolEdits.UpdateReach(changed, now));
        }
    }

    private static ReachFace? Read(JsonNode node)
    {
        if (node["id"]?.GetValue<string>() is not { } id || node["side"]?.GetValue<string>() is not { } side
            || node["z"]?.GetValue<double>() is not { } z || node["boundary"] is not JsonArray boundary)
        {
            return null;
        }
        double[] Point(JsonNode? p) => [p![0]!.GetValue<double>(), p[1]!.GetValue<double>()];
        double[][] Ring(JsonNode? ring) => [.. ((JsonArray)ring!).Select(Point)];
        double[][][] holes = node["holes"] is JsonArray h ? [.. h.Select(Ring)] : [];
        return new ReachFace(Guid.Parse(id), side, z, Ring(boundary), holes);
    }
}
