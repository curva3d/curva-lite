namespace CurvaLite.Commands;

/// <summary>Gives ---- another place, picked in the model: the Position button of its properties.</summary>
[System.Runtime.InteropServices.Guid("fa5cc89f-22d7-4ad6-b265-c2a6c6e1a348")]
public sealed class WindowSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "WindowSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Window;

    private protected override bool HasEnds => false;
}
