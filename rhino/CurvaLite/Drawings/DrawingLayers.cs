using Rhino;
using Rhino.DocObjects;

namespace CurvaLite.Drawings;

/// <summary>
/// Keeps the parts of a drawing on the layer of its block when the user puts it on another one. Else turning off the old
/// layer would still hide it.
/// </summary>
internal static class DrawingLayers
{
    private static readonly HashSet<(uint Doc, Guid Id)> Touched = [];

    public static void Touch(RhinoDoc doc, RhinoObject item)
    {
        if (DrawingRecord.Read(item) is not null)
        {
            Touched.Add((doc.RuntimeSerialNumber, item.Id));
        }
    }

    /// <summary>The document closed.</summary>
    public static void Forget(RhinoDoc doc) => Touched.RemoveWhere(t => t.Doc == doc.RuntimeSerialNumber);

    /// <summary>How many objects wait to be looked at, for tests.</summary>
    internal static int Waiting => Touched.Count;

    /// <summary>Whether a drawing moved to another layer, so that its block must be made again.</summary>
    public static bool Any(RhinoDoc doc) => Moved(doc).Length > 0;

    /// <summary>Make the blocks of those that moved again.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="isRestored">Whether this was undo or redo. That brings the right blocks back by itself.</param>
    public static void Follow(RhinoDoc doc, bool isRestored)
    {
        PlacedDrawing[] moved = Moved(doc);
        Touched.RemoveWhere(t => t.Doc == doc.RuntimeSerialNumber);
        foreach (PlacedDrawing drawing in isRestored ? [] : moved)
        {
            DrawingMaker.FollowLayer(doc, drawing);
        }
    }

    private static PlacedDrawing[] Moved(RhinoDoc doc)
    {
        if (Touched.Count == 0)
        {
            return [];
        }
        Dictionary<Guid, PlacedDrawing?> found = Touched.Where(t => t.Doc == doc.RuntimeSerialNumber)
            .ToDictionary(t => t.Id, t => PlacedDrawing.Find(doc, t.Id) is { } drawing && IsMoved(drawing) ? drawing : null);
        Touched.RemoveWhere(t => t.Doc == doc.RuntimeSerialNumber && found.GetValueOrDefault(t.Id) is null);
        return [.. found.Values.OfType<PlacedDrawing>()];
    }

    private static bool IsMoved(PlacedDrawing drawing)
    {
        int layer = drawing.Block.Attributes.LayerIndex;
        return Array.Exists(drawing.Block.InstanceDefinition.GetObjects(), p => p.Attributes.LayerIndex != layer);
    }
}
