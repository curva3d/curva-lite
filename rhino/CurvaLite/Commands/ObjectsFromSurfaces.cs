using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// The FromSurfaces option of <c>CurtainWall</c>: one curtain wall for each rectangular surface, upright or leaning, that the user picks.
/// The surfaces stay as they are. The rules for which surfaces make one are in the Rust core, not here.
/// </summary>
internal sealed class ObjectsFromSurfaces(ObjectPrompt ask)
{
    private readonly RhinoDoc doc = ask.Model.Doc;
    private readonly List<JsonObject> made = [];
    private readonly List<string> refused = [];

    /// <summary>Make curtain walls from surfaces, again and again until the user gives none.</summary>
    public void RunUntilDone()
    {
        while (Run())
        {
        }
    }

    /// <summary>Ask for the surfaces and make the curtain walls.</summary>
    /// <returns>Whether there were any surfaces.</returns>
    private bool Run()
    {
        GeometryBase[] surfaces = CurvePicking.Pick(
            doc, "Select rectangular surfaces for curtain walls", ObjectType.Surface, ask.Before, ask.Form, ask.Preview, ShowSelected);
        if (surfaces.Length == 0)
        {
            return false;
        }
        Read(surfaces);
        if (made.Count > 0)
        {
            ask.Make([.. made]);
        }
        foreach (string message in refused.Distinct())
        {
            RhinoApp.WriteLine(message);
        }
        doc.Views.Redraw();
        return true;
    }

    /// <summary>Show the curtain walls of the surfaces that are selected now.</summary>
    internal void ShowSelected()
    {
        Read(CurvePicking.Selected(doc));
        ask.Preview.Show(made);
        doc.Views.Redraw();
    }

    private void Read(IEnumerable<GeometryBase> shapes)
    {
        made.Clear();
        refused.Clear();
        foreach (GeometryBase shape in shapes)
        {
            // A surface in the document is a Brep of one face.
            if (Brep.TryConvertBrep(shape) is not { Faces.Count: 1 } brep)
            {
                continue;
            }
            BrepFace surface = brep.Faces[0];
            try
            {
                if (!surface.IsSurface)
                {
                    throw new CoreException("Only a rectangular surface makes a curtain wall. A trimmed surface is skipped.");
                }
                // One surface that cannot be used must not keep the others from becoming a wall.
                JsonObject wall = Add(surface);
                ask.Model.Core.Preview([wall]);
                made.Add(wall);
            }
            catch (CoreException e)
            {
                refused.Add(e.Message);
            }
        }
    }

    /// <summary>The wall of one surface. Its corners go to the core, which gives the line and the height.</summary>
    private JsonObject Add(Surface surface)
    {
        Units units = ask.Model.Units;
        Interval u = surface.Domain(0), v = surface.Domain(1);
        Point3d[] corners = [surface.PointAt(u.T0, v.T0), surface.PointAt(u.T1, v.T0), surface.PointAt(u.T1, v.T1), surface.PointAt(u.T0, v.T1)];
        JsonElement answer = NativeCore.Call(new JsonObject
        {
            ["do"] = "curtain_wall_from_surface",
            ["corners"] = new JsonArray([.. corners.Select(c => (JsonNode)Numbers(units.Metres(c)))]),
        });
        double[] start = Doubles(answer.GetProperty("start")), end = Doubles(answer.GetProperty("end"));
        double height = answer.GetProperty("height").GetDouble();
        double level = corners.Min(c => units.Metres(c)[2]);
        JsonObject settings = ask.Settings.DeepClone().AsObject();
        settings["height"] = JsonValue.Create(height);
        settings["elevation"] = JsonValue.Create(level);
        if (answer.GetProperty("lean").GetDouble() is var lean and not 0)
        {
            settings["lean"] = JsonValue.Create(lean);
        }
        return Edits.AddWall(Guid.NewGuid(), [start[0], start[1], 0], [end[0], end[1], 0], settings, ObjectKind.CurtainWall);
    }

    private static JsonArray Numbers(double[] values) => new([.. values.Select(v => (JsonNode)JsonValue.Create(v))]);

    private static double[] Doubles(JsonElement array) => [.. array.EnumerateArray().Select(e => e.GetDouble())];
}
