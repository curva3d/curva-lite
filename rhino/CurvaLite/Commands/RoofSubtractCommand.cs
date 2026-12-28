using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Takes the area of a closed curve away from a roof, when what is left is still a rectangle.</summary>
[System.Runtime.InteropServices.Guid("d4b0a7e3-2c1f-4e7a-b1d5-6a9c3f0e8b22")]
[CommandStyle(Style.Hidden)]
public sealed class RoofSubtractCommand : RoofAreaCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofSubtract";

    private protected override bool IsAdded => false;
}
