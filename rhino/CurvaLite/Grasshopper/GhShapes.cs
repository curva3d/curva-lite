using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Gh;

/// <summary>
/// Makes the shape of an object from its Grasshopper definition. It is kept apart from what the core builds, so that another way of
/// making a shape from outside, such as a block, can fill <see cref="Shape.Ready"/> in the same way.
/// </summary>
internal static class GhShapes
{
    /// <summary>The shape for what the core says, or null when it could not be made. The user is told why.</summary>
    /// <param name="model">The document.</param>
    /// <param name="member">A column or beam of a Grasshopper style.</param>
    /// <param name="style">The style in its record.</param>
    public static Shape? Make(DocumentModel model, ChangedMember member, GhStyle style)
    {
        GhRun run = member.Grasshopper!;
        try
        {
            if (!GhTrust.Allowed(style))
            {
                return null;
            }
            GhResult result = Run(model, run, style);
            return new Shape(ObjectRecord.FromMember(member.Record).Kind, [], member.Length / member.Scale, member.Scale)
            {
                Ready = [.. result.Copies(style.Pieces.Where(p => p.Model).Select(p => p.Name))],
                ReadyPreview = [.. result.Copies(style.Pieces.Where(p => p.Preview).Select(p => p.Name))],
                ReadyKey = ReadyKey(model, run),
                Looks = member.Looks,
            };
        }
        catch (GhException e)
        {
            model.Report([new Problem(Guid.Empty, e.Message)]);
        }
        catch (Exception e) when (e is IOException or FileNotFoundException or InvalidOperationException or FormatException)
        {
            // Grasshopper's library is missing, or the file is damaged.
            model.Report([new Problem(Guid.Empty, $"Grasshopper could not run the definition: {e.Message}")]);
        }
        return null;
    }

    /// <summary>The shape of a railing of a Grasshopper style along its path, or null when it could not be made.</summary>
    public static Shape? Make(DocumentModel model, ChangedRailing r, GhStyle style) =>
        Along(model, ObjectKind.Railing, r.Grasshopper!, style, r.Length / r.Scale, r.Scale, r.Looks);

    /// <summary>The same for a curtain wall.</summary>
    public static Shape? Make(DocumentModel model, ChangedCurtainWall w, GhStyle style) =>
        Along(model, ObjectKind.CurtainWall, w.Grasshopper!, style, w.Length / w.Scale, w.Scale, w.Looks);

    private static Shape? Along(DocumentModel model, ObjectKind kind, GhRun run, GhStyle style, double length, double size, Dictionary<string, Dictionary<string, Choice>>? looks)
    {
        try
        {
            if (!GhTrust.Allowed(style))
            {
                return null;
            }
            GhResult result = Run(model, run, style);
            return new Shape(kind, [], length, size)
            {
                Ready = [.. result.Copies(style.Pieces.Where(p => p.Model).Select(p => p.Name))],
                ReadyPreview = [.. result.Copies(style.Pieces.Where(p => p.Preview).Select(p => p.Name))],
                ReadyKey = ReadyKey(model, run),
                Looks = looks,
            };
        }
        catch (GhException e)
        {
            model.Report([new Problem(Guid.Empty, e.Message)]);
        }
        catch (Exception e) when (e is IOException or FileNotFoundException or InvalidOperationException or FormatException)
        {
            model.Report([new Problem(Guid.Empty, $"Grasshopper could not run the definition: {e.Message}")]);
        }
        return null;
    }

    /// <summary>Run with the lengths and curves in the unit of the document.</summary>
    private static GhResult Run(DocumentModel model, GhRun run, GhStyle style)
    {
        double scale = run.HasLengths ? model.Units.Scale : 1;
        (Dictionary<string, JsonNode> values, Dictionary<string, Point3d[]> curves) = run.In(scale);
        return GhRunner.Run(run.Key, style, values, curves, scale);
    }

    private static string ReadyKey(DocumentModel model, GhRun run) =>
        run.HasLengths && Math.Abs(model.Units.Scale - 1) > 1e-9 ? $"{run.Key} {model.Units.Scale:R}" : run.Key;

    /// <summary>The Grasshopper style in the record of a railing or curtain wall.</summary>
    public static GhStyle StyleOf(JsonElement record) =>
        record.GetProperty("style").GetProperty("grasshopper").Deserialize<GhStyle>(CoreSession.Names)!;

    /// <summary>
    /// The shape of a door or window of a Grasshopper style, or null when it could not be made. The wall is cut by the opening that the core
    /// builds, whose edges are kept as the outline. The parts ticked for plan only come as parts of their own, named for it.
    /// </summary>
    public static (Shape? Shape, GhHole? Hole) Make(DocumentModel model, ChangedDoor door, GhStyle style)
    {
        GhRun run = door.Grasshopper!;
        try
        {
            if (!GhTrust.Allowed(style))
            {
                return (null, null);
            }
            GhResult result = Run(model, run, style);
            IEnumerable<string> plan = style.Parts.Where(p => p.Plan && !p.Model).Select(p => p.Name);
            Shape shape = new Shape(ObjectRecord.FromDoor(door.Record).Kind, [], 0, door.Scale)
            {
                Ready = [.. result.Copies(style.Parts.Where(p => p.Model).Select(p => p.Name)), .. result.Copies(plan)],
                ReadyPreview = [.. result.Copies(style.Parts.Where(p => p.Preview).Select(p => p.Name))],
                ReadyKey = ReadyKey(model, run),
                Lines = door.Outline,
                Looks = door.Looks,
                PlanOnly = [.. plan],
                ModelOnly = [.. style.Parts.Where(p => p.Model && !p.Plan).Select(p => p.Name)],
            };
            return (shape, HoleOf(model, door, style, result));
        }
        catch (GhException e)
        {
            model.Report([new Problem(Guid.Empty, e.Message)]);
        }
        catch (Exception e) when (e is IOException or FileNotFoundException or InvalidOperationException or FormatException)
        {
            model.Report([new Problem(Guid.Empty, $"Grasshopper could not run the definition: {e.Message}")]);
        }
        return (null, null);
    }

    /// <summary>
    /// The hole that what the definition made cuts, in metres. A closed flat curve chosen as the hole cuts its own shape; a solid
    /// chosen, or nothing chosen, cuts a box. Null when that is flat or empty.
    /// </summary>
    private static GhHole? HoleOf(DocumentModel model, ChangedDoor door, GhStyle style, GhResult result)
    {
        double scale = door.Scale / model.Units.Scale;
        BoundingBox Around(IEnumerable<string> names)
        {
            BoundingBox all = BoundingBox.Empty;
            foreach ((_, GeometryBase geometry) in result.Copies(names))
            {
                all.Union(geometry.GetBoundingBox(true));
            }
            return all;
        }
        double[][]? outline = null;
        // A number chosen as the hole has no box.
        BoundingBox box = BoundingBox.Empty;
        if (style.HoleOutput is { } chosen)
        {
            box = Around([chosen]);
            if (result.Copies([chosen]).Select(c => c.Geometry).ToArray() is [Curve curve])
            {
                outline = Outline(curve, model.Doc.ModelAbsoluteTolerance, scale);
            }
        }
        if (!box.IsValid)
        {
            string[] models = [.. style.Parts.Where(p => p.Model).Select(p => p.Name)];
            box = Around(models.Length > 0 ? models : style.Parts.Select(p => p.Name));
        }
        if (!box.IsValid)
        {
            return null;
        }
        double width = (box.Max.X - box.Min.X) * scale;
        double height = (box.Max.Z - box.Min.Z) * scale;
        return width > 1e-6 && height > 1e-6 ? new GhHole([width, height], outline) : null;
    }

    /// <summary>
    /// The corners of a closed curve that stands flat across the door, across and up as the core keeps a shape: the middle of its
    /// lowest edge at zero, anticlockwise. Curved sides are followed by short straight ones. Null for any other curve.
    /// </summary>
    private static double[][]? Outline(Curve curve, double tolerance, double scale)
    {
        BoundingBox box = curve.GetBoundingBox(true);
        if (!curve.IsClosed || box.Max.Y - box.Min.Y > tolerance)
        {
            return null;
        }
        if (!curve.TryGetPolyline(out Polyline corners))
        {
            using PolylineCurve? along = curve.ToPolyline(tolerance, RhinoMath.ToRadians(5), 0, 0);
            if (along is null || !along.TryGetPolyline(out corners))
            {
                return null;
            }
        }
        double middle = (box.Min.X + box.Max.X) / 2;
        List<double[]> points = [.. corners.Take(corners.Count - 1).Select(p => new[] { (p.X - middle) * scale, (p.Z - box.Min.Z) * scale })];
        double twiceArea = points.Select((p, i) => (p, q: points[(i + 1) % points.Count])).Sum(s => s.p[0] * s.q[1] - s.p[1] * s.q[0]);
        if (twiceArea < 0)
        {
            points.Reverse();
        }
        return points.Count < 3 ? null : [.. points];
    }

    /// <summary>The Grasshopper style in the record of a door or a window.</summary>
    public static GhStyle StyleOf(ChangedDoor door)
    {
        // A door keeps its style as door_style and a window as style.
        JsonElement record = door.Record;
        JsonElement style = record.TryGetProperty("door_style", out JsonElement own) && own.ValueKind == JsonValueKind.Object ? own : record.GetProperty("style");
        return style.GetProperty("grasshopper").Deserialize<GhStyle>(CoreSession.Names)!;
    }

    /// <summary>The Grasshopper style in the record of a column.</summary>
    public static GhStyle StyleOf(ChangedMember member) =>
        member.Record.GetProperty("style").GetProperty("grasshopper").Deserialize<GhStyle>(CoreSession.Names)!;

    /// <summary>The numbers that the definition gave for an object, or none when it did not run in this session.</summary>
    public static IReadOnlyDictionary<string, double> Numbers(Tracked tracked) =>
        tracked.GhKey is { } key && GhRunner.Known(key) is { } result ? result.Numbers : new Dictionary<string, double>();
}
