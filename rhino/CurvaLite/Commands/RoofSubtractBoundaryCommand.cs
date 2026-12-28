namespace CurvaLite.Commands;

/// <summary>Subtract Boundary of roofs: a closed curve taken away from a roof makes a courtyard, or cuts its outline.</summary>
public sealed class RoofSubtractBoundaryCommand : RoofBoundaryCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofSubtractBoundary";

    private protected override bool IsAdded => false;
}
