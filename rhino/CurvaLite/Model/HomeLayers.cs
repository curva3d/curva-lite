using Rhino;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>The layers that new objects go on, whatever layer is current.</summary>
internal static class HomeLayers
{
    /// <summary>The layer of opening elevations and of the tags that they give doors and windows.</summary>
    public const string Documentation = "Documentation";

    /// <summary>Another layer for new objects of one kind, while a command makes them.</summary>
    private static (ObjectKind Kind, int Layer)? instead;

    /// <summary>The name of the layer for a kind of object.</summary>
    public static string Name(ObjectKind kind) => kind == ObjectKind.Furniture ? "Furniture" : $"{kind.Words()}s";

    /// <summary>
    /// The layer for a new object. It is made when the document does not have it, as part of the undo step
    /// that is open. One that is there stays as the user made it, also when it is off or locked.
    /// </summary>
    public static int For(RhinoDoc doc, ObjectKind kind) => instead is { } other && other.Kind == kind ? other.Layer : Named(doc, HomeLayerChoice.NameOf(doc, kind));

    /// <summary>The same for a layer with this name.</summary>
    public static int Named(RhinoDoc doc, string name)
    {
        // Rhino sees names that differ only in capitals as the same. A sublayer is another layer.
        Layer? found = doc.Layers.FirstOrDefault(l => !l.IsDeleted && l.ParentLayerId == Guid.Empty
            && string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
        int index = found?.Index ?? doc.Layers.Add(new Layer { Name = name });
        return index >= 0 ? index : doc.Layers.CurrentLayerIndex;
    }

    /// <summary>Make new objects of a kind on another layer.</summary>
    public static void Using(ObjectKind kind, int layer, Action make)
    {
        instead = (kind, layer);
        try
        {
            make();
        }
        finally
        {
            instead = null;
        }
    }
}
