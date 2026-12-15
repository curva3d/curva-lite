using System.Runtime.InteropServices;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Mouse messages that go only to a view of this Rhino. The real mouse is not used.</summary>
internal static class MouseMessages
{
    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr keys, IntPtr place);

    public static System.Drawing.Point Pixel(RhinoView view, Point3d at) => OnRhino.Now(() =>
    {
        Point2d c = view.ActiveViewport.WorldToClient(at);
        return new System.Drawing.Point((int)Math.Round(c.X), (int)Math.Round(c.Y));
    });

    /// <summary>What Windows sends for a double-click: the second press has a message of its own.</summary>
    public static void DoubleClick(RhinoView view, System.Drawing.Point at, int keys = 0)
    {
        IntPtr window = OnRhino.Now(() => view.Handle);
        IntPtr place = (at.Y << 16) | (at.X & 0xffff);
        foreach ((uint message, int held) in new[] { (0x200u, 0), (0x201u, 1), (0x202u, 0), (0x203u, 1), (0x202u, 0) })
        {
            PostMessage(window, message, held | keys, place);
            Thread.Sleep(30);
        }
        Thread.Sleep(300);
    }

    /// <summary>Press, move when the places differ, and let go.</summary>
    /// <param name="view">Where to.</param>
    /// <param name="from">Where to press.</param>
    /// <param name="to">Where to let go.</param>
    /// <param name="keys">Shift is 4 and Ctrl is 8.</param>
    public static void Drag(RhinoView view, System.Drawing.Point from, System.Drawing.Point to, int keys = 0)
    {
        IntPtr window = OnRhino.Now(() => view.Handle);
        void Send(uint message, int held, System.Drawing.Point p)
        {
            PostMessage(window, message, held | keys, (p.Y << 16) | (p.X & 0xffff));
            Thread.Sleep(60);
        }
        Send(0x200, 0, from);
        Send(0x201, 1, from);
        Thread.Sleep(from == to ? 50 : 250);
        for (int i = 1; from != to && i <= 5; i++)
        {
            Send(0x200, 1, new(from.X + ((to.X - from.X) * i / 5), from.Y + ((to.Y - from.Y) * i / 5)));
        }
        Send(0x202, 0, to);
        Thread.Sleep(300);
        if (!OnRhino.Now(Rhino.Commands.Command.InCommand))
        {
            OnRhino.WaitUntilIdle();
        }
    }
}
