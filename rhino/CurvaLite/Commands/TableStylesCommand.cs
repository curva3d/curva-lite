using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Opens the window with the table styles.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a51")]
public sealed class TableStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Table;

    /// <summary>The style that the panel wants the window to open on, instead of the first.</summary>
    internal static string? Next { get; set; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        string? first = Next;
        Next = null;
        return DrawingPrompts.Guarded(() => Show(Models.For(doc), Kind, mode, first));
    }
}
