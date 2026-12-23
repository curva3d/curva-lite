using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// Makes one slab, roof or space for each closed curve or level surface that the user picks. What was picked stays as it is.
/// A space is picked one at a time, and each one gets its own name before it is made, as in VisualARQ.
/// </summary>
internal sealed class ObjectsFromAreas(ObjectPrompt ask, ObjectKind kind, bool isSurfaces)
{
    private readonly RhinoDoc doc = ask.Model.Doc;
    private readonly FlatAreas areas = new(ask.Model.Doc, kind == ObjectKind.Space, objects: kind == ObjectKind.Roof ? "roofs" : "slabs",
        keepsSlope: kind == ObjectKind.Slab);
    private readonly List<JsonObject> made = [];
    private readonly List<string> refused = [];

    /// <summary>Make objects from curves or surfaces, again and again until the user gives none.</summary>
    public void RunUntilDone()
    {
        if (kind == ObjectKind.Space)
        {
            // What was selected before the command is ignored, as in VisualARQ: each curve or surface is picked one at a
            // time, and its New Space window opens for it.
            while (RunOneSpace())
            {
            }
            return;
        }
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
            doc, isSurfaces ? $"Select {(kind == ObjectKind.Slab ? "flat" : "level")} surfaces for {wanted}" : $"Select closed curves for {wanted}",
            isSurfaces ? ObjectType.Surface : ObjectType.Curve, ask.Before, ask.Form, ask.Preview, ShowSelected);
        if (shapes.Length == 0)
        {
            return false;
        }
        Read(shapes);
        Make();
        return true;
    }

    /// <summary>Pick one curve or surface, name the space it makes, and make it.</summary>
    /// <returns>Whether the user picked one; false when the user stops.</returns>
    private bool RunOneSpace()
    {
        string prompt = isSurfaces ? "Select a level surface for a space" : "Select a closed curve for a space";
        Guid? picked = ObjectPicking.One(doc, prompt, item => Accepts(item.Geometry), isSurfaces ? ObjectType.Surface : ObjectType.Curve);
        if (picked is not { } id || doc.Objects.FindId(id)?.Geometry is not { } shape)
        {
            return false;
        }
        Read([shape]);
        Make();
        return true;
    }

    /// <summary>Whether a picked object can make a space or a slab.</summary>
    private bool Accepts(GeometryBase shape) => isSurfaces
        ? Brep.TryConvertBrep(shape) is { Faces.Count: 1 }
        : shape is Curve;

    /// <summary>Name each space that was read, then make them and say what was refused.</summary>
    private void Make()
    {
        // A space picked on its own gets its name, as in VisualARQ. Enter keeps
        // the name that is offered.
        if (kind == ObjectKind.Space && made.Count > 0)
        {
            if (SpaceCommand.AskName(ask) is not { } name)
            {
                made.Clear();
                return;
            }
            foreach (JsonObject space in made)
            {
                space["settings"]!["name"] = name;
            }
        }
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
        doc.Views.Redraw();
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

    private JsonObject Add(FlatArea area) => kind switch
    {
        ObjectKind.Space => SpaceEdits.Add(
            Guid.NewGuid(), SpaceEdits.Outline(area.Area), area.Height / ask.Model.Units.Scale, SpatialElements.Around(doc), ask.Settings),
        ObjectKind.Roof => Edits.AddRoof(Guid.NewGuid(), Edits.OutlineOf(area.Area), ask.OnPlane(area.Height)),
        _ => Edits.AddSlab(Guid.NewGuid(), area.IsSloped ? area.Area : Edits.OutlineOf(area.Area), ask.OnPlane(area.Height)),
    };
}
