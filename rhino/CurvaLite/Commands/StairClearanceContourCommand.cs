using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Draws the outline of the hole that a stair needs, as a closed curve at the height of its top, to cut a slab with. It is the
/// hole of <c>SlabSubtractStair</c>. The curve does not follow the stair afterwards.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5f")]
public sealed class StairClearanceContourCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "StairClearanceContour";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (ObjectPicking.One(doc, ObjectKind.Stair) is not { } stair || Models.Find(doc) is not { } model
            || Ask(doc, "Free height above the steps") is not { } free || Ask(doc, "Thickness of the slab above") is not { } thickness)
        {
            return Result.Cancel;
        }
        Clearance clearance = model.Core.StairClearance(stair, free, thickness);
        double scale = model.Units.Scale;
        foreach (double[][] outline in clearance.Outlines)
        {
            Point3d[] corners = [.. outline.Select(p => new Point3d(p[0] * scale, p[1] * scale, clearance.Z * scale))];
            doc.Objects.AddPolyline([.. corners, corners[0]]);
        }
        doc.Views.Redraw();
        RhinoApp.WriteLine($"{clearance.Outlines.Length} closed curve{(clearance.Outlines.Length == 1 ? string.Empty : "s")} made at the top of the stair.");
        return Result.Success;
    });

    /// <summary>Asks for a length. It has no starting value, so it has to be typed.</summary>
    private static double? Ask(RhinoDoc doc, string prompt)
    {
        while (true)
        {
            using GetString get = new();
            get.SetCommandPrompt(prompt);
            switch (get.Get())
            {
                case GetResult.String when SettingField.ReadLength(get.StringResult(), doc, out double typed):
                    return typed;
                case GetResult.String:
                    RhinoApp.WriteLine($"“{get.StringResult()}” is not a length.");
                    continue;
                default:
                    return null;
            }
        }
    }
}
