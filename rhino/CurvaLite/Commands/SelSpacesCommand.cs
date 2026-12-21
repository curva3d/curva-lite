using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all spaces of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("e58c0bd0-eda4-4368-af9e-378a7320da7e")]
public sealed class SelSpacesCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelSpaces";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Space;
}
