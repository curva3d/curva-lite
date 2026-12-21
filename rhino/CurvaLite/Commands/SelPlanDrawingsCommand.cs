using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all plan drawings of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("3fc78885-427a-4ffa-9565-31b26fc578c3")]
public sealed class SelPlanDrawingsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelPlanDrawings";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.PlanDrawing;
}
