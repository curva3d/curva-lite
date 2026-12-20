namespace CurvaLite;

/// <summary>The names of the kinds of objects.</summary>
internal static class KindNames
{
    /// <summary>For the user: "Curtain wall".</summary>
    public static string Words(this ObjectKind kind) => kind switch
    {
        ObjectKind.CurtainWall => "Curtain wall",
        ObjectKind.OpeningElevation => "Opening elevation",
        ObjectKind.OwnProfile => "Own profile",
        _ => kind.ToString(),
    };

    /// <summary>For the core: "curtain_wall".</summary>
    public static string Key(this ObjectKind kind) => kind.Words().ToLowerInvariant().Replace(' ', '_');
}
