using CurvaLite.Selection;

namespace CurvaLite.Commands;

/// <summary>Selects all tables of the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("adbe104a-8ebb-4fe9-977c-dbe1172eab99")]
public sealed class SelTablesCommand : SelectKindCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SelTables";

    /// <inheritdoc/>
    private protected override SelectionKind Kind => SelectionKind.Table;
}
