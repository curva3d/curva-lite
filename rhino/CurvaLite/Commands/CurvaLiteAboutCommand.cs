using CurvaLite.UI;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Shows the version, the Rhino version and the licence. A hyphenated run only prints them on the command line.</summary>
[System.Runtime.InteropServices.Guid("9a3ad92f-d433-4409-a5a1-96f7c0ce18f4")]
public sealed class CurvaLiteAboutCommand : ModelCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "CurvaLiteAbout";

    /// <inheritdoc/>
    protected override bool WorksInAnyFile => true;

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
        if (mode == RunMode.Scripted)
        {
            foreach (string line in AboutFacts.Lines())
            {
                RhinoApp.WriteLine(line);
            }
            return Result.Success;
        }
        new AboutWindow().ShowModal();
        return Result.Success;
    }
}
