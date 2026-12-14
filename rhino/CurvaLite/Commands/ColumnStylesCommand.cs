namespace CurvaLite.Commands;

/// <summary>Opens the window with the column styles.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a23")]
public sealed class ColumnStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Column;
}
