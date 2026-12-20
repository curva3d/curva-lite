namespace CurvaLite.Commands;

/// <summary>Opens the window with the furniture from blocks styles.</summary>
[System.Runtime.InteropServices.Guid("d1a0c8e2-3f0b-4c57-9a7e-5b1e2f6d7a02")]
public sealed class FurnitureStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Furniture;
}
