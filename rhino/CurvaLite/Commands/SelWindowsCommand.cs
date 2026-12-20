using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all windows of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("0f60909a-a0e8-4392-802c-1fa4a64dee93")]
public sealed class SelWindowsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelWindows";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Window;
}
