using CurvaLite.UI;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Shows the toolbar of Curva Lite, also when it was closed or did not come along with an update.</summary>
[System.Runtime.InteropServices.Guid("a6149154-1204-44ed-9e4a-8432a758f70e")]
public sealed class CurvaLiteToolbarCommand : ModelCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "CurvaLiteToolbar";

    /// <inheritdoc/>
    protected override bool WorksInAnyFile => true;

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
        OurToolbar.ShowSoon(() => { }, () => RhinoApp.WriteLine($"The toolbar file could not be opened: {OurToolbar.FilePath}"));
        return Result.Success;
    }
}
