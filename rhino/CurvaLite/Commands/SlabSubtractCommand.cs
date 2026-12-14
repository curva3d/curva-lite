namespace CurvaLite.Commands;

/// <summary>Takes the areas of closed curves away from a slab: as holes, or at its edge.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0f")]
public sealed class SlabSubtractCommand : SlabAreaCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SlabSubtract";

    private protected override bool IsAdded => false;
}
