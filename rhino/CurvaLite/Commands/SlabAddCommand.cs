namespace CurvaLite.Commands;

/// <summary>Joins the areas of closed curves to a slab.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0e")]
public sealed class SlabAddCommand : SlabAreaCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SlabAdd";

    private protected override bool IsAdded => true;
}
