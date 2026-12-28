using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// Whether the list shows the elevation of a level from zero in the model, the start, or from its building. The choice is
/// kept in the file. Nothing moves when it changes: only what the list shows and what a typed elevation means.
/// </summary>
internal static class ElevationBase
{
    private const string Key = "CurvaLite.ElevationsFromBuilding";

    public static bool IsFromZero(RhinoDoc doc) => doc.Strings.GetValue(Key) != "yes";

    /// <summary>Changes the choice. It is not an undo step: it changes what is shown, not the model.</summary>
    public static void Set(RhinoDoc doc, bool fromZero)
    {
        Models.MustBeReadable(doc);
        doc.Strings.SetString(Key, fromZero ? "" : "yes");
    }
}
