using CurvaLite.UI;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Opens the panel with the sections.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a09")]
public sealed class SectionsCommand : ModelCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "Sections";

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
        if (mode == RunMode.Interactive)
        {
            Places.OpenPanel(typeof(SectionsPanel));
            return Result.Success;
        }
        // A script cannot use a panel.
        foreach (SectionRow row in SectionRow.Of(doc))
        {
            RhinoApp.WriteLine($"{row.Reference}: {row.Name}");
        }
        return Result.Success;
    }
}
