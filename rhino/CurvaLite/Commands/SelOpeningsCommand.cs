using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all openings of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("64de88d3-2597-4159-a3ec-6fd4caf7b99c")]
public sealed class SelOpeningsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelOpenings";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Opening;
}
