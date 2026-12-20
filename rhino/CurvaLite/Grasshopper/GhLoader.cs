using Rhino;
using Rhino.PlugIns;

namespace CurvaLite.Gh;

/// <summary>A definition could not be read or run. The message is for the user.</summary>
internal sealed class GhException(string message) : Exception(message);

/// <summary>
/// Loads Grasshopper when a style needs it. This class does not name a Grasshopper type, so that using it never
/// loads Grasshopper's library by itself.
/// </summary>
internal static class GhLoader
{
    private static readonly Guid Grasshopper = new("b45a29b1-4343-4035-989e-044e8580d9cf");

    private static bool ready;

    /// <summary>Whether Grasshopper is installed.</summary>
    public static bool IsInstalled => PlugIn.PlugInExists(Grasshopper, out _, out _);

    /// <summary>Load Grasshopper, without its window, when that was not done yet.</summary>
    public static void Ensure()
    {
        if (ready)
        {
            return;
        }
        if (!IsInstalled || !PlugIn.LoadPlugIn(Grasshopper))
        {
            throw new GhException("Grasshopper is needed for this style.");
        }
        GhReader.StartHeadless(RhinoApp.GetPlugInObject("Grasshopper"));
        ready = true;
    }
}
