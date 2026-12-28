using System.Drawing;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Gives each edge of a roof its own slope, as VisualARQ does: click an edge, which lights up, type its angle, click the next
/// edge, and Enter finishes. An angle of 90 degrees makes that edge a gable. The roof is made one whole change, so it is never
/// left half done. The edges are the ones the core numbers, from the corner that the outline starts with.
/// </summary>
[System.Runtime.InteropServices.Guid("8e1c5843-8811-4798-86b2-acfc18161388")]
public sealed class RoofEdgeSlopesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofEdgeSlopes";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (ObjectPicking.One(doc, ObjectKind.Roof) is not { } roof || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        Units units = Units.Of(doc);
        // The core gives plan points in metres. The edge is picked in plan only, so the height is not needed to find it.
        Point3d[] corners = [.. model.Core.RoofOutline(roof).Select(p => units.Point([p[0], p[1], 0]))];
        if (corners.Length < 3)
        {
            return Result.Failure;
        }
        SortedDictionary<int, double> slopes = PickSlopes(doc, corners);
        if (slopes.Count == 0)
        {
            return Result.Cancel;
        }
        // The edges that were set before and not clicked now keep their slopes.
        foreach ((int edge, double angle) in SlopesOf(model, roof))
        {
            slopes.TryAdd(edge, angle);
        }
        JsonArray list = [];
        foreach ((int edge, double angle) in slopes)
        {
            list.Add(new JsonArray(JsonValue.Create(edge), JsonValue.Create(angle)));
        }
        // One edit with both settings: a by-edge roof with no edge slopes would be a roof with none at all.
        model.Edit(new JsonObject
        {
            ["do"] = "change_roofs",
            ["ids"] = Edits.Ids([roof]),
            ["settings"] = new JsonObject { ["form"] = JsonValue.Create("by_edge"), ["edge_slopes"] = list },
        });
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>The slopes that the edges of a roof have of their own.</summary>
    private static List<(int Edge, double Angle)> SlopesOf(DocumentModel model, Guid roof)
    {
        JsonNode? settings = model.Get(roof) is { } known ? JsonNode.Parse(known.Record.Text)?["settings"] : null;
        return settings?["form"]?.GetValue<string>() == "by_edge" && settings["edge_slopes"] is JsonArray own
            ? [.. own.Select(pair => (pair!["edge"]!.GetValue<int>(), pair["angle"]!.GetValue<double>()))]
            : [];
    }

    /// <summary>Asks for the edges, in turn, and their angles, until Enter. The edges are numbered from 1, as the core counts them.</summary>
    private static SortedDictionary<int, double> PickSlopes(RhinoDoc doc, Point3d[] corners)
    {
        SortedDictionary<int, double> slopes = [];
        while (true)
        {
            using GetPoint pick = new();
            pick.SetCommandPrompt(slopes.Count == 0 ? "Click an edge of the roof, Enter to finish" : "Click the next edge, Enter to finish");
            // The edge that a click would take lights up as the mouse moves, so the user sees which one it is.
            pick.DynamicDraw += (_, e) =>
            {
                int hot = NearestEdge(corners, e.CurrentPoint);
                e.Display.DrawLine(corners[hot], corners[(hot + 1) % corners.Length], Color.Red, 4);
            };
            // Enter, or anything but a point, ends the edges that are chosen so far.
            if (pick.Get() != GetResult.Point)
            {
                return slopes;
            }
            if (!IsNearEdge(corners, pick.Point()))
            {
                RhinoApp.WriteLine("That point is not near an edge of the roof.");
                continue;
            }
            int edge = NearestEdge(corners, pick.Point()) + 1;
            using GetNumber angle = new();
            angle.SetCommandPrompt($"Slope of edge {edge} in degrees, up to 90 (90 makes a gable)");
            angle.SetLowerLimit(0, true);
            angle.SetUpperLimit(90, false);
            if (angle.Get() == GetResult.Number)
            {
                slopes[edge] = angle.Number();
            }
            doc.Views.Redraw();
        }
    }

    /// <summary>Whether a point is close enough to an edge, seen from above, to mean it: within a quarter of the size of the roof.</summary>
    public static bool IsNearEdge(Point3d[] corners, Point3d at)
    {
        int edge = NearestEdge(corners, at);
        return Distance(corners, edge, at) <= new BoundingBox(corners).Diagonal.Length / 4;
    }

    /// <summary>How far a point is from an edge, seen from above.</summary>
    private static double Distance(Point3d[] corners, int edge, Point3d at)
    {
        Line line = new(corners[edge], corners[(edge + 1) % corners.Length]);
        Point3d near = line.ClosestPoint(new Point3d(at.X, at.Y, corners[edge].Z), true);
        return new Vector2d(near.X - at.X, near.Y - at.Y).Length;
    }

    /// <summary>The index of the edge nearest to a point, seen from above: edge n+1 runs from corner n to corner n+1.</summary>
    public static int NearestEdge(Point3d[] corners, Point3d at)
    {
        int best = 0;
        double bestDistance = double.MaxValue;
        for (int i = 0; i < corners.Length; i++)
        {
            double distance = Distance(corners, i, at);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best;
    }
}
