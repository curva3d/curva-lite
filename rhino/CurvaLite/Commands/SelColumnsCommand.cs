using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all columns of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("c816115a-dc9d-47fd-86a3-046e5b1df715")]
public sealed class SelColumnsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelColumns";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Column;
}
