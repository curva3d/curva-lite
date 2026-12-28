using System.Runtime.ExceptionServices;
using Rhino;
using Rhino.Commands;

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
                throw new TimeoutException($"Rhino did not finish. It may be waiting for an answer. The command line says: {RhinoApp.CommandPrompt}");
            }
        }
        if (error is not null)
        {
            ExceptionDispatchInfo.Throw(error);
        }
        return result;
    }

    /// <summary>Start a command as a button does, and wait until it asks for something.</summary>
    public static void StartCommand(string command)
    {
        RhinoApp.InvokeOnUiThread(() => RhinoApp.RunScript(RhinoDoc.ActiveDoc.RuntimeSerialNumber, command, true));
        // What is asked in the same moment waits until the command is done.
        Thread.Sleep(500);
        for (int i = 0; !Now(() => Rhino.Commands.Command.InCommand() && UI.InsertWindow.Current is not null); i++)
        {
            NUnit.Framework.Assert.That(i, NUnit.Framework.Is.LessThan(100), "it takes too long");
            Thread.Sleep(50);
        }
    }

    /// <summary>
    /// Stop a command that still waits for an answer, as Esc does. A test that failed can leave one, and Rhino can crash
    /// when a program replaces the document under it.
    /// </summary>
    public static void StopCommand()
    {
        for (int i = 0; Now(() => Command.InCommand()); i++)
        {
            if (i == 50)
            {
                throw new InvalidOperationException("A command does not stop.");
            }
            RhinoApp.SendKeystrokes("!", true);
            Thread.Sleep(100);
        }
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