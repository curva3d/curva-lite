namespace CurvaLite.Commands;

/// <summary>Opens the window with the roof styles.</summary>
[System.Runtime.InteropServices.Guid("c1d8f5a2-7a3b-4e0e-9a41-5b6f0d2e8c02")]
public sealed class RoofStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Roof;
}
