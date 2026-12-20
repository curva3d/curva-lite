using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Lets the user pick one object of Curva Lite.</summary>
internal static class ObjectPicking
{
    /// <summary>Let the user pick one or more objects of a kind. What was selected before is used at once.</summary>
    /// <returns>The objects. None when the user stops.</returns>
    public static Guid[] Several(RhinoDoc doc, ObjectKind kind)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt($"Select {HomeLayers.Name(kind).ToLowerInvariant()}");
        get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item)?.Kind == kind);
        Guid[] picked = get.GetMultiple(1, 0) == GetResult.Object ? [.. get.Objects().Select(o => o.ObjectId)] : [];
        // They must not count as picked for the next question.
        foreach (Guid id in picked)
        {
            doc.Objects.Select(id, false);
        }
        return picked;
    }

    /// <returns>The object, or null when the user stops.</returns>
    public static Guid? One(RhinoDoc doc, ObjectKind kind) =>
        One(doc, $"Select {kind.Words().ToLowerInvariant()}", item => ObjectRecord.Read(item)?.Kind == kind);

    /// <returns>The object, or null when the user stops or presses Enter.</returns>
    /// <param name="filter">What kind of object, which is a block of Curva Lite unless said otherwise.</param>
    public static Guid? One(RhinoDoc doc, string prompt, Func<RhinoObject, bool> can, ObjectType filter = ObjectType.InstanceReference)
    {
        using GetObject get = new() { GeometryFilter = filter, SubObjectSelect = false };
        get.SetCommandPrompt(prompt);
        get.SetCustomGeometryFilter((item, _, _) => can(item));
        get.AcceptNothing(true);
        get.AcceptCustomMessage(true);
        GetResult result;
        do
        {
            result = get.Get();
        }
        while (result == GetResult.CustomMessage && InsertWindow.Current?.HasWanted != true);
        Guid? picked = result == GetResult.Object ? get.Object(0).ObjectId : null;
        // It must not count as picked for the next question.
        if (picked is { } id)
        {
            doc.Objects.Select(id, false);
        }
        return picked;
    }
}
