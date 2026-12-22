using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all roofs of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("19d62523-c609-4968-9cc0-9b3c6ec108c2")]
public sealed class SelRoofsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelRoofs";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Roof;
}
