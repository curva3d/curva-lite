namespace CurvaLite.Commands;

/// <summary>Takes back what <c>SpatialElementSet</c> did.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a35")]
public sealed class SpatialElementUnsetCommand : SpatialElementCommand
{
    private protected override bool IsSet => false;

    /// <inheritdoc/>
    public override string EnglishName => "SpatialElementUnset";
}
