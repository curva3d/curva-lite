using CurvaLite.Core;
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
    /// <inheritdoc/>
    public override string EnglishName => "SlabSubtractStair";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (ObjectPicking.One(doc, ObjectKind.Slab) is not { } slab || ObjectPicking.One(doc, ObjectKind.Stair) is not { } stair
            || AskHeight(doc) is not { } free || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        if (SlabAreaCommand.Message([slab], model.Edit(Edits.SubtractStair(slab, stair, free))) is { } message)
        {
            RhinoApp.WriteLine(message);
        }
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>Ask for the free height. It has no starting value, so there is nothing to show before it is typed.</summary>
    private static double? AskHeight(RhinoDoc doc)
    {
        while (true)
        {
            using GetString get = new();
            get.SetCommandPrompt("Free height above the steps");
            switch (get.Get())
            {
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
