namespace CurvaLite.Commands;

/// <summary>Opens the window with the tag styles.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a41")]
public sealed class TagStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Tag;
}
