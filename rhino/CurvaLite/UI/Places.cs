using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>Where Curva Lite's panels and its insert window open. Rhino keeps this with the settings of the plug-in.</summary>
internal static class Places
{
    private const string Window = "InsertWindowPlace";

    /// <summary>How far a window stays from the edge that it starts at, in points.</summary>
    private const int Gap = 16;

    /// <summary>Rhino's own panels beside which a new one is easy to find and wide enough, the best one first.</summary>
    private static readonly Guid[] Neighbours = [PanelIds.ObjectProperties, PanelIds.Layers, PanelIds.Display];

    private static PersistentSettings? Settings => Rhino.PlugIns.PlugIn.Find(typeof(CurvaLitePlugIn).Assembly)?.Settings;

    /// <summary>
    /// Open a panel. The first time it comes beside the Properties panel, as Rhino would open it small and floating. After
    /// that Rhino opens it where the user left it.
    /// </summary>
    public static void OpenPanel(Type panel)
    {
        string opened = $"Opened{panel.Name}";
        bool isFirst = Settings is { } settings && !(settings.TryGetBool(opened, out bool was) && was);
        if (isFirst && !Panels.IsPanelVisible(panel.GUID))
        {
            Settings!.SetBool(opened, true);
            if (Array.Exists(Neighbours, n => Panels.IsPanelVisible(n) && Panels.OpenPanel(Panels.PanelDockBar(n), panel.GUID, true) != Guid.Empty))
            {
                return;
            }
        }
        Panels.OpenPanel(panel.GUID, true);
    }

    /// <summary>Open a panel as the first time again, for tests.</summary>
    internal static void Forget(Type panel) => Settings?.DeleteItem($"Opened{panel.Name}");

    /// <summary>Put the insert window where the user left it, or else at the right edge of the Rhino window.</summary>
    public static void Put(Form window)
    {
        if (window.Owner is not { } rhino)
        {
            return;
        }
        Eto.Drawing.Point place = Kept ?? new(rhino.Bounds.Right - window.Width - Gap, rhino.Bounds.Center.Y - (window.Height / 2));
        window.Location = OnScreen(place, window.Size);
    }

    /// <summary>Where the insert window was last, or null before the first time.</summary>
    internal static Eto.Drawing.Point? Kept =>
        Settings is { } settings && settings.TryGetPoint(Window, out System.Drawing.Point last) ? new(last.X, last.Y) : null;

    /// <summary>Remember where the insert window is.</summary>
    public static void Keep(Form window) => Settings?.SetPoint(Window, new System.Drawing.Point(window.Location.X, window.Location.Y));

    /// <summary>The nearest place that is wholly on a screen, as a second screen can be gone.</summary>
    internal static Eto.Drawing.Point OnScreen(Eto.Drawing.Point place, Eto.Drawing.Size size)
    {
        Eto.Drawing.RectangleF screen = Screen.FromPoint(place).WorkingArea;
        return new(
            (int)Math.Max(screen.Left, Math.Min(place.X, screen.Right - size.Width)),
            (int)Math.Max(screen.Top, Math.Min(place.Y, screen.Bottom - size.Height)));
    }
}
