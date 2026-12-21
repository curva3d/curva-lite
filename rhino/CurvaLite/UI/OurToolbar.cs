using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The toolbar and the menu of Curva Lite. Rhino opens the toolbar file of a plug-in only the first time that it loads the
/// plug-in. A newer version stands in another folder, so without this its toolbar would stay away after an update.
/// </summary>
internal static class OurToolbar
{
    private const string Seen = "ToolbarVersion";

    /// <summary>The toolbar file that belongs to this version.</summary>
    internal static string FilePath { get; } = Path.Combine(Path.GetDirectoryName(typeof(OurToolbar).Assembly.Location)!, "CurvaLite.rui");

    /// <summary>Show the toolbar once for each new version, when Rhino has started. After that the user decides whether it is open.</summary>
    public static void ShowAfterUpdate(PersistentSettings settings)
    {
        if (settings.GetString(Seen, "") == AboutFacts.Version)
        {
            return;
        }
        ShowSoon(() => settings.SetString(Seen, AboutFacts.Version), () => { });
    }

    /// <summary>
    /// Show the toolbar as soon as Rhino is idle. Not from inside a command: after some commands that were cancelled, Rhino no longer
    /// passes the name of the toolbar on to a script that a command runs.
    /// </summary>
    /// <param name="shown">What to do when the toolbar is there.</param>
    /// <param name="failed">What to do when its file could not be opened.</param>
    public static void ShowSoon(Action shown, Action failed)
    {
        RhinoApp.Idle += First;

        void First(object? sender, EventArgs e)
        {
            RhinoApp.Idle -= First;
            Guard.Run(() => (Show() ? shown : failed)());
        }
    }

    /// <summary>
    /// Open the toolbar file of this version when it is not open, and show its toolbar where the user had it. Files of other versions are
    /// closed. In Rhino 8 a toolbar file always says that it has no groups, so a script of Rhino itself shows the toolbar.
    /// </summary>
    /// <returns>Whether the toolbar file is open now.</returns>
    private static bool Show()
    {
        if (!Open())
        {
            return false;
        }
        RhinoApp.RunScript("_-ShowToolbar \"CurvaLite.Objects\"", false);
        return true;
    }

    private static bool Open()
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }
        foreach (ToolbarFile old in RhinoApp.ToolbarFiles.Where(f => f.Name == "CurvaLite" && !IsOurs(f)).ToArray())
        {
            old.Close(false);
        }
        return RhinoApp.ToolbarFiles.Any(IsOurs) || RhinoApp.ToolbarFiles.Open(FilePath) is not null;
    }

    private static bool IsOurs(ToolbarFile file) =>
        string.Equals(Path.GetFullPath(file.Path), Path.GetFullPath(FilePath), StringComparison.OrdinalIgnoreCase);
}
