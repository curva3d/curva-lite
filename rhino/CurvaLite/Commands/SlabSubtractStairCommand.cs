using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Cuts the hole that a stair needs in the slab above it. The hole does not follow the stair afterwards.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a29")]
public sealed class SlabSubtractStairCommand : Command
{
    /// <summary>The height above the steps that stays free, in metres, unless the user types another.</summary>
    private const double FreeHeight = 2;

    /// <inheritdoc/>
    public override string EnglishName => "SlabSubtractStair";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (ObjectPicking.One(doc, ObjectKind.Slab) is not { } slab || ObjectPicking.One(doc, ObjectKind.Stair) is not { } stair
            || AskHeight(doc, slab, stair) is not { } free || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        model.Edit(Edits.SubtractStair(slab, stair, free));
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>Ask for the free height, while the views show the hole for the one that is offered.</summary>
    private static double? AskHeight(RhinoDoc doc, Guid slab, Guid stair)
    {
        using PreviewConduit preview = new(doc);
        preview.Show(Edits.SubtractStair(slab, stair, FreeHeight));
        doc.Views.Redraw();
        while (true)
        {
            using GetString get = new();
            get.SetCommandPrompt("Free height above the steps");
            get.SetDefaultString(SettingField.ShowLength(FreeHeight, doc));
            get.AcceptNothing(true);
            switch (get.Get())
            {
                case GetResult.Nothing:
                    return FreeHeight;
                case GetResult.String when SettingField.ReadLength(get.StringResult(), doc, out double typed):
                    return typed;
                case GetResult.String:
                    RhinoApp.WriteLine($"“{get.StringResult()}” is not a height.");
                    continue;
                default:
                    return null;
            }
        }
    }
}
