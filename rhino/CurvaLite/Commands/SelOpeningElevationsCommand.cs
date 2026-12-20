using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all opening elevations of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("a4aadc85-67a5-43be-a433-51767477ac8e")]
public sealed class SelOpeningElevationsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelOpeningElevations";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.OpeningElevation;
}
