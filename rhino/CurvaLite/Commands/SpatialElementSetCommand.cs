namespace CurvaLite.Commands;

/// <summary>Lets objects close off rooms, as walls do.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a34")]
public sealed class SpatialElementSetCommand : SpatialElementCommand
{
    private protected override bool IsSet => true;

    /// <inheritdoc/>
    public override string EnglishName => "SpatialElementSet";
}
