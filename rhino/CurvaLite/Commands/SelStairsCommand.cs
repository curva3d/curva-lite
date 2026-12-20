using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all stairs of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("f26d3892-752e-43fd-8d82-00f55ebc9db8")]
public sealed class SelStairsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelStairs";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Stair;
}
