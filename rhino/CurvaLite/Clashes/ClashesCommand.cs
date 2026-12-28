using CurvaLite.Commands;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Clashes;

/// <summary>Opens the panel with the clash tests and the clashes they found.</summary>
[System.Runtime.InteropServices.Guid("3c1e9a52-7d4b-4f0e-9b86-2a6d5e1f4c01")]
public sealed class ClashesCommand : ModelCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "Clashes";

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
        if (mode == RunMode.Interactive)
        {
            Places.OpenPanel(typeof(ClashesPanel));
        }
        return Result.Success;
    }
}
