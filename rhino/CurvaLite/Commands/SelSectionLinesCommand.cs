using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all section lines of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("538ddc08-b455-4cfc-8843-a0b52499010f")]
public sealed class SelSectionLinesCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelSectionLines";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.SectionLine;
}
