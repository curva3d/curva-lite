using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// Makes one slab or space for each closed curve or level surface that the user picks. What was picked stays as it is.
/// </summary>
internal sealed class ObjectsFromAreas(ObjectPrompt ask, ObjectKind kind, bool isSurfaces)
{
    private readonly RhinoDoc doc = ask.Model.Doc;
    private readonly FlatAreas areas = new(ask.Model.Doc, kind == ObjectKind.Space);
    private readonly List<JsonObject> made = [];
    private readonly List<string> refused = [];

    /// <summary>Make objects from curves or surfaces, again and again until the user gives none.</summary>
    public void RunUntilDone()
    {
        while (Run())
        {
        }
    }

    /// <summary>Ask for the curves or surfaces and make the objects.</summary>
    /// <returns>Whether there were any.</returns>
    private bool Run()
    {
        string wanted = $"{kind.ToString().ToLowerInvariant()}s";
        GeometryBase[] shapes = CurvePicking.Pick(
            doc, isSurfaces ? $"Select level surfaces for {wanted}" : $"Select closed curves for {wanted}",
            isSurfaces ? ObjectType.Surface : ObjectType.Curve, ask.Before, ask.Form, ask.Preview, ShowSelected);
        if (shapes.Length == 0)
        {
            return false;
        }
        Read(shapes);
        if (made.Count > 0)
        {
            ask.Make([.. made]);
        }
        foreach (string message in refused.Distinct())
        {
            RhinoApp.WriteLine(message);
        }
        if (areas.Skipped.Message() is { } skipped)
        {
            RhinoApp.WriteLine(skipped);
        }
        return true;
    }

    /// <summary>Show the objects of what is selected now.</summary>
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
        foreach (FlatArea area in areas.Of(shapes))
        {
            JsonObject one = Add(area);
            try
            {
                // One outline that cannot be used must not keep the others from becoming one.
                ask.Model.Core.Preview([one]);
                made.Add(one);
            }
            catch (CoreException e)
            {
                refused.Add(e.Message);
            }
        }
    }

    private JsonObject Add(FlatArea area) => kind == ObjectKind.Space
        ? SpaceEdits.Add(Guid.NewGuid(), SpaceEdits.Outline(area.Area), area.Height / ask.Model.Units.Scale, SpatialElements.Around(doc), ask.Settings)
        : Edits.AddSlab(Guid.NewGuid(), Edits.OutlineOf(area.Area), ask.OnPlane(area.Height));
}
