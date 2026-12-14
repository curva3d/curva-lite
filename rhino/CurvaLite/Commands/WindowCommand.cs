namespace CurvaLite.Commands;

/// <summary>Places windows.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a25")]
public sealed class WindowCommand : PlaceInWallCommand
{
    private protected override ObjectKind Kind => ObjectKind.Window;
}
