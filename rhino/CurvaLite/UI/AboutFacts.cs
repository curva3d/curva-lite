using System.Diagnostics;
using Rhino;

namespace CurvaLite.UI;

/// <summary>What About and Help show and open: the version, the licence and the web addresses.</summary>
internal static class AboutFacts
{
    public const string Licence = "GPL-3.0-or-later";
    public const string Website = "https://github.com/curva3d/curva-lite";
    public const string Help = "https://github.com/curva3d/curva-lite#readme";

    /// <summary>The version of the plug-in, as three numbers.</summary>
    public static string Version => typeof(CurvaLitePlugIn).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "";

    /// <summary>The version of Rhino that runs the plug-in.</summary>
    public static string RhinoVersion => RhinoApp.Version.ToString();

    /// <summary>The lines for the command line, which the window shows too.</summary>
    public static string[] Lines() =>
    [
        $"Curva Lite {Version}",
        $"Rhino {RhinoVersion}",
        $"Licence: {Licence}",
        Website,
    ];

    /// <summary>Opens an address in the browser of the computer.</summary>
    /// <exception cref="System.ComponentModel.Win32Exception">No program opens the address.</exception>
    public static void Open(string address) => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
}
