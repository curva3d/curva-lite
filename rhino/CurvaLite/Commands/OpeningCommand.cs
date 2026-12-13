namespace CurvaLite.Commands;

/// <summary>Places openings: plain holes.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a04")]
public sealed class OpeningCommand : PlaceInWallCommand
{
    private protected override ObjectKind Kind => ObjectKind.Opening;
}
