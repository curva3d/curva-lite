using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all tags of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("289b9d34-124e-4d1d-8b17-a15af9769554")]
public sealed class SelTagsCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelTags";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Tag;
}
