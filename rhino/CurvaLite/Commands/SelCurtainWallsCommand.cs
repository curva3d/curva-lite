using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all curtain walls of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("90277e14-d3f8-4241-ac26-5d81e463f256")]
public sealed class SelCurtainWallsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelCurtainWalls";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.CurtainWall;
}
