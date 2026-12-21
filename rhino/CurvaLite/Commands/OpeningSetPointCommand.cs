namespace CurvaLite.Commands;

/// <summary>Gives ---- another place, picked in the model: the Position button of its properties.</summary>
[System.Runtime.InteropServices.Guid("85eeadea-3996-4484-81b8-9e260a68041c")]
public sealed class OpeningSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "OpeningSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Opening;

    private protected override bool HasEnds => false;
}
