namespace CurvaLite.Commands;

/// <summary>Opens the window with the space styles.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a31")]
public sealed class SpaceStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Space;
}
