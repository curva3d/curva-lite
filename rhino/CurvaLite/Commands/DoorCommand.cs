namespace CurvaLite.Commands;

/// <summary>Places doors.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a02")]
public sealed class DoorCommand : PlaceInWallCommand
{
    private protected override ObjectKind Kind => ObjectKind.Door;
}
