using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all section drawings of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("fc341d8e-1ca1-49b0-b268-aaa8a94c1827")]
public sealed class SelSectionDrawingsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelSectionDrawings";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.SectionDrawing;
}
