using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all slabs of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("19d62523-c609-4968-9cc0-9b3c6ec108b1")]
public sealed class SelSlabsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelSlabs";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Slab;
}
