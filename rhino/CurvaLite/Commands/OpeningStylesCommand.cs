namespace CurvaLite.Commands;

/// <summary>Opens the window with the opening styles.</summary>
[System.Runtime.InteropServices.Guid("8c4e2b7a-1d3f-4b68-a7e2-6f9b0c5d2a02")]
public sealed class OpeningStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Opening;
}
