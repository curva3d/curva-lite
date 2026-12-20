using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all furniture of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("d1a0c8e2-3f0b-4c57-9a7e-5b1e2f6d7a07")]
public sealed class SelFurnitureCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelFurniture";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Furniture;
}
