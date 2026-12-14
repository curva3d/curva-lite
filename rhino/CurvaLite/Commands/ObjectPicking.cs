using Rhino;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Lets the user pick one object of Curva Lite.</summary>
internal static class ObjectPicking
{
    /// <returns>The object, or null when the user stops.</returns>
    public static Guid? One(RhinoDoc doc, ObjectKind kind)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt($"Select {kind.ToString().ToLowerInvariant()}");
        get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item)?.Kind == kind);
        Guid? picked = get.Get() == GetResult.Object ? get.Object(0).ObjectId : null;
        // It must not count as picked for the next question.
        if (picked is { } id)
        {
            doc.Objects.Select(id, false);
        }
        return picked;
    }
}
