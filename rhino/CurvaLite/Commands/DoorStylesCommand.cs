namespace CurvaLite.Commands;

/// <summary>Opens the window with the door styles.</summary>
[System.Runtime.InteropServices.Guid("2f0d1c5e-7b9a-4a53-9c31-5d4e8a6b7c01")]
public sealed class DoorStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Door;
}
