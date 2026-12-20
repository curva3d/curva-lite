using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all railings of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("47c3f7ed-1508-4a4e-a286-2c2468633610")]
public sealed class SelRailingsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelRailings";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Railing;
}
