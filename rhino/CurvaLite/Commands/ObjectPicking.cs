using Rhino;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Lets the user pick one object of Curva Lite.</summary>
internal static class ObjectPicking
{
    /// <returns>The object, or null when the user stops.</returns>
    public static Guid? One(RhinoDoc doc, ObjectKind kind) =>
        One(doc, $"Select {kind.Words().ToLowerInvariant()}", item => ObjectRecord.Read(item)?.Kind == kind);

    /// <returns>The object, or null when the user stops or presses Enter.</returns>
    public static Guid? One(RhinoDoc doc, string prompt, Func<RhinoObject, bool> can)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt(prompt);
        get.SetCustomGeometryFilter((item, _, _) => can(item));
        get.AcceptNothing(true);
        Guid? picked = get.Get() == GetResult.Object ? get.Object(0).ObjectId : null;
        // It must not count as picked for the next question.
        if (picked is { } id)
        {
            doc.Objects.Select(id, false);
        }
        return picked;
    }
}
