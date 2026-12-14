using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Tests;

/// <summary>
/// A command that still waits for a point when the model is replaced. Rhino itself cancels it first. A program that does
/// not can make Rhino crash, also when the waiting command is not one of ours.
/// </summary>
public sealed class WaitingCommandTests : RhinoTest
{
    [TestCase("_-Door")]
    [TestCase("_Wall")]
    [TestCase("_-FloorSlab")]
    public void ANewModelAfterCancellingWorks(string command)
    {
        uint before = OnRhino.Now(() => Doc.RuntimeSerialNumber);
        RhinoApp.InvokeOnUiThread(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, command, true));
        // What is asked in the same moment waits until the command is done.
        Thread.Sleep(500);
        Until(() => Command.InCommand());
        OnRhino.StopCommand();
        OnRhino.Now(() => Doc.Modified = false);
        RhinoApp.SendKeystrokes("_-New _None", true);
        Until(() => Doc.RuntimeSerialNumber != before);
        OnRhino.Do(() => Doc.ModelUnitSystem = UnitSystem.Meters);
        Wall(0, 0, 4, 0);
    }

    private static void Until(Func<bool> isSo)
    {
        for (int i = 0; !OnRhino.Now(isSo); i++)
        {
            Assert.That(i, Is.LessThan(100), "it takes too long");
            Thread.Sleep(50);
        }
    }
}
