using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all doors of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("902dfb85-fb7d-4b16-853a-fa5e4983a4a1")]
public sealed class SelDoorsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelDoors";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Door;
}
