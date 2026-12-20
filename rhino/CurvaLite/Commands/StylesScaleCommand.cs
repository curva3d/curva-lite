using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Makes every size of every style larger or smaller by a number, one undo step. It is what "No" does when the unit of the file
/// changes and the styles are to keep their numbers: after a change from millimetres to metres, 1000 gives every style the number it had.
/// A script cannot answer the question that Curva Lite asks then, so it runs this command.
/// </summary>
[System.Runtime.InteropServices.Guid("c3e95a17-48d2-4f6b-9b0e-7d1a2f5c8e64")]
public sealed class StylesScaleCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "StylesScale";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using GetNumber get = new();
        get.SetCommandPrompt("How many times larger the styles become");
        get.SetLowerLimit(1e-9, false);
        if (get.Get() != GetResult.Number)
        {
            return Result.Cancel;
        }
        Models.For(doc).Edit(Edits.ScaleStyles(get.Number()));
        doc.Views.Redraw();
        RhinoApp.WriteLine("The sizes of the styles were scaled.");
        return Result.Success;
    });
}
