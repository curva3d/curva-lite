using Rhino;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>The layers that new walls and doors go on, whatever layer is current.</summary>
internal static class HomeLayers
{
    /// <summary>The name of the layer for a kind of object.</summary>
    public static string Name(ObjectKind kind) => kind == ObjectKind.Wall ? "Walls" : "Doors";

    /// <summary>
    /// The layer for a new object. It is made when the document does not have it, as part of the undo step
    /// that is open. One that is there stays as the user made it, also when it is off or locked.
    /// </summary>
    public static int For(RhinoDoc doc, ObjectKind kind)
    {
        string name = Name(kind);
        // Rhino sees names that differ only in capitals as the same. A sublayer is another layer.
        Layer? found = doc.Layers.FirstOrDefault(l => !l.IsDeleted && l.ParentLayerId == Guid.Empty
            && string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
        int index = found?.Index ?? doc.Layers.Add(new Layer { Name = name });
        return index >= 0 ? index : doc.Layers.CurrentLayerIndex;
    }
}
