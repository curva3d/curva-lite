namespace CurvaLite.Commands;

/// <summary>Gives ---- another place, picked in the model: the Position button of its properties.</summary>
[System.Runtime.InteropServices.Guid("a56e2bff-2543-4e12-9469-816c2063f886")]
public sealed class DoorSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "DoorSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Door;

    private protected override bool HasEnds => false;
}
