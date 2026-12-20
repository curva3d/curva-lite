using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all guides of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("984021ae-feee-498e-9ddd-f7919fd2c728")]
public sealed class SelGuidesCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelGuides";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Guide;
}
