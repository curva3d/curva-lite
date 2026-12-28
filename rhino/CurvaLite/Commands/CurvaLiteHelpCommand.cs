using CurvaLite.UI;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Opens the help of Curva Lite in the browser. A hyphenated run only prints the address, and opens nothing.</summary>
[System.Runtime.InteropServices.Guid("4f5d3db4-ead9-4a00-90ad-7d9fe64e3d15")]
public sealed class CurvaLiteHelpCommand : ModelCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "CurvaLiteHelp";

    /// <inheritdoc/>
    protected override bool WorksInAnyFile => true;

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
        if (mode == RunMode.Scripted)
        {
            RhinoApp.WriteLine(AboutFacts.Help);
            return Result.Success;
        }
        try
        {
            AboutFacts.Open(AboutFacts.Help);
            return Result.Success;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            RhinoApp.WriteLine($"The browser could not open {AboutFacts.Help}.");
            return Result.Failure;
        }
    }
}
