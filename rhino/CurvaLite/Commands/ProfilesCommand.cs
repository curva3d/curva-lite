namespace CurvaLite.Commands;

/// <summary>Opens the list of own profiles, to rename them, give them another curve, or delete one that nothing uses.</summary>
[System.Runtime.InteropServices.Guid("c7a35b41-0d6f-4e2b-9b88-3a1f6e0d5c22")]
public sealed class ProfilesCommand : StylesCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "Profiles";

    private protected override ObjectKind Kind => ObjectKind.OwnProfile;
}
