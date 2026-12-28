namespace CurvaLite.Commands;

/// <summary>Add Boundary of roofs: a closed curve added to a roof fills the courtyard it covers.</summary>
public sealed class RoofAddBoundaryCommand : RoofBoundaryCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofAddBoundary";

    private protected override bool IsAdded => true;
}
