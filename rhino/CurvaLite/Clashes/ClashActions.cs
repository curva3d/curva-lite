using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Clashes;

/// <summary>What the list of clashes does with Rhino: colours, selection and zoom. None of it changes the model.</summary>
internal static class ClashActions
{
    /// <summary>Colour a clash in the views. Null clears the colours.</summary>
    public static void Show(RhinoDoc doc, Clash? clash)
    {
        ClashDisplay.Show(doc, clash);
        doc.Views.Redraw();
    }

    /// <summary>Select the objects in Rhino, and no others.</summary>
    public static void Select(RhinoDoc doc, params ClashObject[] items)
    {
        doc.Objects.UnselectAll();
        foreach (ClashObject item in items)
        {
            doc.Objects.Select(item.Id, true);
        }
        doc.Views.Redraw();
    }

    /// <summary>Zoom the active view to the objects, all of them in one view.</summary>
    public static void Zoom(RhinoDoc doc, params ClashObject[] items)
    {
        BoundingBox box = BoundingBox.Empty;
        foreach (ClashObject item in items)
        {
            box.Union(item.Box);
        }
        if (box.IsValid)
        {
            doc.Views.ActiveView?.ActiveViewport.ZoomBoundingBox(box);
            doc.Views.Redraw();
        }
    }
}
