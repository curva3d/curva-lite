namespace CurvaLite.Commands;

/// <summary>Opens the window with the styles of opening elevations.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a7c")]
public sealed class OpeningElevationStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.OpeningElevation;
}
