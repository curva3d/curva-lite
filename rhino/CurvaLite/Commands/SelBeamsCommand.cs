using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all beams of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("657a8c2d-4002-4111-a668-ea22d48fca08")]
public sealed class SelBeamsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelBeams";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Beam;
}
