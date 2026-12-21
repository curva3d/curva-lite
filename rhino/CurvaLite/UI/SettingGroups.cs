namespace CurvaLite.UI;

/// <summary>The groups in which the settings of an object are shown, in their order.</summary>
internal enum SettingGroup
{
    General,
    Display,
    Geometry,
    Location,
}

/// <summary>Which group a setting is in, and which groups the user folded.</summary>
internal static class SettingGroups
{
    private static readonly HashSet<string> General =
        ["name", "reference", "description", "tag", "style", "load_bearing", "title", "enabled", "level", "section"];

    private static readonly HashSet<string> Display =
        ["plan_visibility", "aperture", "text", "orientation", "fixed_position", "text_direction", "text_place", "show_boundary", "scale"];

    private static readonly HashSet<string> Location =
    [
        "alignment", "alignment_offset", "horizontal_alignment", "vertical_alignment", "horizontal_offset", "vertical_offset",
        "rotation", "vertical", "mirrored", "elevation", "link_to_level", "position", "top", "bottom", "insertion_point",
    ];

    /// <summary>The names of the groups that are folded. They stay so in every window and panel until Rhino closes.</summary>
    private static readonly HashSet<string> Folded = [];

    /// <summary>The group of a setting. Whatever has no other place says something about the shape.</summary>
    public static SettingGroup Of(string key) => General.Contains(key) ? SettingGroup.General
        : Display.Contains(key) ? SettingGroup.Display
        : Location.Contains(key) ? SettingGroup.Location
        : SettingGroup.Geometry;

    public static bool IsFolded(string group) => Folded.Contains(group);

    public static void Fold(string group, bool isFolded)
    {
        if (isFolded)
        {
            Folded.Add(group);
        }
        else
        {
            Folded.Remove(group);
        }
    }
}
