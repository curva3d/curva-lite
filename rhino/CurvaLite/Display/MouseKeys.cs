using Eto.Forms;
using MouseCallbackEventArgs = Rhino.UI.MouseCallbackEventArgs;

namespace CurvaLite.Display;

/// <summary>The keys that are held during a click.</summary>
internal static class MouseKeys
{
    /// <summary>Whether Ctrl is held, or Command on a Mac, which Rhino uses there for the same.</summary>
    public static bool IsCtrlDown(this MouseCallbackEventArgs e) =>
        e.CtrlKeyDown || (OperatingSystem.IsMacOS() && Keyboard.Modifiers.HasFlag(Keys.Application));
}
