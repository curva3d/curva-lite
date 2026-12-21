using CurvaLite.UI;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Shows the toolbar of Curva Lite, also when it was closed or did not come along with an update.</summary>
[System.Runtime.InteropServices.Guid("a6149154-1204-44ed-9e4a-8432a758f70e")]
[CommandStyle(Style.ScriptRunner)]
public sealed class CurvaLiteToolbarCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "CurvaLiteToolbar";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        if (OurToolbar.Show())
        {
            return Result.Success;
        }
        RhinoApp.WriteLine($"The toolbar file could not be opened: {OurToolbar.FilePath}");
        return Result.Failure;
    }
}
