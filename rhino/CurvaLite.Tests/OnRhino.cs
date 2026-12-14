using System.Runtime.ExceptionServices;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>Does things on Rhino's own thread, one at a time, and waits until Rhino is idle again.</summary>
internal static class OnRhino
{
    public static void Do(Action action) => Get(() =>
    {
        action();
        return 0;
    });

    public static T Get<T>(Func<T> action)
    {
        try
        {
            return Now(action);
        }
        finally
        {
            WaitUntilIdle();
        }
    }

    /// <summary>The same without waiting, for while a command runs: Rhino is not idle then.</summary>
    public static T Now<T>(Func<T> action)
    {
        T result = default!;
        Exception? error = null;
        using (ManualResetEventSlim done = new())
        {
            RhinoApp.InvokeOnUiThread(() =>
            {
                try
                {
                    result = action();
                }
                catch (Exception e)
                {
                    error = e;
                }
                done.Set();
            });
            if (!done.Wait(TimeSpan.FromMinutes(2)))
            {
                throw new TimeoutException("Rhino did not finish. It may be waiting for an answer.");
            }
        }
        if (error is not null)
        {
            ExceptionDispatchInfo.Throw(error);
        }
        return result;
    }

    public static void WaitUntilIdle()
    {
        using ManualResetEventSlim idle = new();
        void Note(object? sender, EventArgs e) => idle.Set();
        RhinoApp.InvokeOnUiThread(() => RhinoApp.Idle += Note);
        idle.Wait(TimeSpan.FromSeconds(5));
        RhinoApp.InvokeOnUiThread(() => RhinoApp.Idle -= Note);
    }
}