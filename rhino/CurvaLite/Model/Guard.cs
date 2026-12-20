using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>
/// For what Rhino or a window calls outside of a command. An error there must never end Rhino, and the user must know that
/// something went wrong.
/// </summary>
internal static class Guard
{
    /// <summary>Do something, and say what went wrong.</summary>
    /// <param name="action">What to do.</param>
    /// <param name="say">Where to say it. Without one, on the command line.</param>
    /// <returns>Whether it went well.</returns>
    public static bool Run(Action action, Action<string>? say = null)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            string message = e is CoreException ? e.Message : $"Curva Lite had a problem: {e.Message}";
            if (say is null)
            {
                RhinoApp.WriteLine(message);
            }
            else
            {
                say(message);
            }
            return false;
        }
    }
}
