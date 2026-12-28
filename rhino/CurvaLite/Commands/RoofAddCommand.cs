using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Joins the area of a closed curve to a roof, when what is left is still a rectangle.</summary>
[System.Runtime.InteropServices.Guid("d4b0a7e3-2c1f-4e7a-b1d5-6a9c3f0e8b21")]
[CommandStyle(Style.Hidden)]
public sealed class RoofAddCommand : RoofAreaCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofAdd";

    private protected override bool IsAdded => true;
}
