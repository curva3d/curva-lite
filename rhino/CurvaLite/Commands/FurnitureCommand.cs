namespace CurvaLite.Commands;

/// <summary>Places furniture from blocks.</summary>
[System.Runtime.InteropServices.Guid("d1a0c8e2-3f0b-4c57-9a7e-5b1e2f6d7a01")]
public sealed class FurnitureCommand : PlaceBlocksCommand
{
    private protected override ObjectKind Kind => ObjectKind.Furniture;
}
