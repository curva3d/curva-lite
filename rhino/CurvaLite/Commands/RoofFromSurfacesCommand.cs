using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Makes a roof from flat surfaces that the user picks: one roof, with a sloped slab for each face (VisualARQ's Composite roof).</summary>
[System.Runtime.InteropServices.Guid("91980dc9-2fe3-458b-a94f-a28009d99ca9")]
public sealed class RoofFromSurfacesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofFromSurfaces";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Roof, mode);
        new Surfaces(ask).RunUntilDone();
        return Result.Success;
    });

    /// <summary>Picks surfaces again and again, making one roof from each set of them, until the user gives none.</summary>
    private sealed class Surfaces(ObjectPrompt ask)
    {
        private readonly RhinoDoc doc = ask.Model.Doc;
        private JsonObject? roof;
        private readonly List<string> refused = [];

        /// <summary>Make roofs from surfaces until the user gives none.</summary>
        public void RunUntilDone()
        {
            while (Run())
            {
            }
        }

        /// <summary>Ask for the surfaces and make the roof.</summary>
        /// <returns>Whether there were any surfaces.</returns>
        private bool Run()
        {
            GeometryBase[] shapes = CurvePicking.Pick(
                doc, "Select flat surfaces for a roof", ObjectType.Surface, ask.Before, ask.Form, ask.Preview, ShowSelected);
            if (shapes.Length == 0)
            {
                return false;
            }
            Read(shapes);
            if (roof is not null)
            {
                ask.Make(roof);
            }
            foreach (string message in refused.Distinct())
            {
                RhinoApp.WriteLine(message);
            }
            doc.Views.Redraw();
            return true;
        }

        /// <summary>Show the roof of the surfaces that are selected now.</summary>
        internal void ShowSelected()
        {
            Read(CurvePicking.Selected(doc));
            if (roof is not null)
            {
                ask.Preview.Show([roof]);
            }
            doc.Views.Redraw();
        }

        /// <summary>Read the flat faces of the surfaces into one roof. A face that is not flat is refused, and the others still make it.</summary>
        private void Read(IEnumerable<GeometryBase> shapes)
        {
            roof = null;
            refused.Clear();
            Units units = ask.Model.Units;
            List<JsonArray> faces = [];
            foreach (GeometryBase shape in shapes)
            {
                if (Brep.TryConvertBrep(shape) is not { } brep)
                {
                    continue;
                }
                foreach (BrepFace face in brep.Faces)
                {
                    // The corners of the outer edge: a flat face gives its outline.
                    Point3d[] corners = [.. face.OuterLoop.Trims.Select(t => t.StartVertex.Location)];
                    if (corners.Length < 3)
                    {
                        refused.Add("A surface without a closed outline is skipped.");
                        continue;
                    }
                    faces.Add(new JsonArray([.. corners.Select(c => (JsonNode)Numbers(units.Metres(c)))]));
                }
            }
            if (faces.Count == 0)
            {
                return;
            }
            try
            {
                roof = Edits.AddRoofFromSurfaces(Guid.NewGuid(), faces, ask.Settings.DeepClone().AsObject());
                ask.Model.Core.Preview([roof]);
            }
            catch (CoreException e)
            {
                refused.Add(e.Message);
                roof = null;
            }
        }

        private static JsonArray Numbers(double[] values) => new([.. values.Select(v => (JsonNode)JsonValue.Create(v))]);
    }
}
