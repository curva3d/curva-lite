using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// The FromCurves and FromSurface options of <c>FloorSlab</c>: one slab for each closed curve or level surface that the
/// user picks. What was picked stays as it is.
/// </summary>
internal sealed class SlabsFromShapes(ObjectPrompt ask, bool isSurfaces)
{
    private readonly RhinoDoc doc = ask.Model.Doc;
    private readonly FlatAreas areas = new(ask.Model.Doc);
    private readonly List<JsonObject> slabs = [];
    private readonly List<string> refused = [];

    /// <summary>Ask for the curves or surfaces and make the slabs.</summary>
    public void Run()
    {
        GeometryBase[] shapes = CurvePicking.Pick(
            doc, isSurfaces ? "Select level surfaces for slabs" : "Select closed curves for slabs",
            isSurfaces ? ObjectType.Surface : ObjectType.Curve, ask.Form, ask.Preview, ShowSelected);
        if (shapes.Length == 0)
        {
            return;
        }
        Read(shapes);
        if (slabs.Count > 0)
        {
            ask.Make([.. slabs]);
        }
        foreach (string message in refused.Distinct())
        {
            RhinoApp.WriteLine(message);
        }
        if (areas.Skipped.Message() is { } skipped)
        {
            RhinoApp.WriteLine(skipped);
        }
    }

    /// <summary>Show the slabs of what is selected now.</summary>
    internal void ShowSelected()
    {
        Read(CurvePicking.Selected(doc));
        ask.Preview.Show(slabs);
        doc.Views.Redraw();
    }

    private void Read(IEnumerable<GeometryBase> shapes)
    {
        slabs.Clear();
        refused.Clear();
        foreach (FlatArea area in areas.Of(shapes))
        {
            JsonObject slab = Edits.AddSlab(Guid.NewGuid(), Edits.OutlineOf(area.Area), ask.OnPlane(area.Height));
            try
            {
                // One outline that cannot be a slab must not keep the others from becoming one.
                ask.Model.Core.Preview([slab]);
                slabs.Add(slab);
            }
            catch (CoreException e)
            {
                refused.Add(e.Message);
            }
        }
    }
}
