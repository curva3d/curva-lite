using System.Runtime.InteropServices;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>
/// Whether the test Rhino is on the screen. A minimised one does not draw its views, so clicks and times can be different there
/// from what a user gets. Each test starts in the state that was asked for, whoever opened the window meanwhile.
/// </summary>
internal static class TestWindow
{
    private const int ShowWithoutFocus = 4, MinimiseWithoutFocus = 7;

    /// <summary>Whether the tests run with the window shown.</summary>
    public static bool IsWanted { get; } = Environment.GetEnvironmentVariable("CURVALITE_TEST_SHOWN") == "1";

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int how);

    public static void Prepare()
    {
        IntPtr window = OnRhino.Get(RhinoApp.MainWindowHandle);
        if (IsIconic(window) != IsWanted)
        {
            return;
        }
        ShowWindow(window, IsWanted ? ShowWithoutFocus : MinimiseWithoutFocus);
        // Rhino gives its views their size again.
        Thread.Sleep(1000);
        OnRhino.WaitUntilIdle();
    }
}
