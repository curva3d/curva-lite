using System.Runtime.InteropServices;
using NUnitLite;
using Rhino;
using Rhino.PlugIns;

[assembly: Guid("c0a1d5d4-6a0e-4c53-8a35-5d1f3a2f9e22")]
[assembly: PlugInDescription(DescriptionType.Organization, "Curva Lite contributors")]

namespace CurvaLite.Tests;

/// <summary>
/// Runs the tests in a real Rhino and closes it. The tests run beside Rhino's own thread and send it one
/// action at a time, because undo and object updates only happen between commands.
/// </summary>
public sealed class TestPlugIn : PlugIn
{
    /// <inheritdoc/>
    protected override LoadReturnCode OnLoad(ref string errorMessage)
    {
        string? output = Environment.GetEnvironmentVariable("CURVALITE_TEST_OUTPUT");
        if (output is null)
        {
            errorMessage = "These tests are started by tools/test-rhino.ps1.";
            return LoadReturnCode.ErrorShowDialog;
        }
        new Thread(() => Run(output)) { IsBackground = true, Name = "Curva Lite tests" }.Start();
        return LoadReturnCode.Success;
    }

    private static void Run(string output)
    {
        int failed = -1;
        using (StreamWriter text = new(output) { AutoFlush = true })
        {
            try
            {
                OnRhino.WaitUntilIdle();
                List<string> arguments = ["--noresult", "--nocolor", "--labels=After"];
                if (Environment.GetEnvironmentVariable("CURVALITE_TEST_WHERE") is { Length: > 0 } where)
                {
                    arguments.Add("--where=" + where);
                }
                // Not disposed: that would close the file before the last line is written.
                NUnit.Common.ExtendedTextWrapper writer = new(text);
                failed = new AutoRun(typeof(TestPlugIn).Assembly).Execute([.. arguments], writer, TextReader.Null);
            }
            catch (Exception e)
            {
                text.WriteLine(e);
            }
            text.WriteLine($"Finished: {failed}");
        }
        OnRhino.Do(() =>
        {
            foreach (RhinoDoc doc in RhinoDoc.OpenDocuments())
            {
                doc.Modified = false;
            }
            RhinoApp.Exit();
        });
    }
}