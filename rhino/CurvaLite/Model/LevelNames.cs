using CurvaLite.Core;

namespace CurvaLite;

/// <summary>Finds a building or a level of a file by the name that was typed or chosen, and lists them for a choice.</summary>
internal static class LevelNames
{
    /// <summary>Every level of every building, in the order of the list, with the place it has.</summary>
    public static IEnumerable<(Building Building, Level Level, LevelPlace Place)> All(FileLevels levels) =>
        levels.List.Buildings.SelectMany(b => b.Levels.Select(l => (b, l)))
            .Where(p => levels.Place(p.l.Id) is not null)
            .Select(p => (p.b, p.l, levels.Place(p.l.Id)!));

    /// <summary>
    /// The level with this building and level name, ignoring case and spaces at the ends. Null when there is none, and then
    /// <paramref name="problem"/> says why, for the user.
    /// </summary>
    public static LevelPlace? Find(FileLevels levels, string building, string level, out string? problem)
    {
        problem = null;
        if (levels.List.Buildings.Length == 0)
        {
            problem = "This file has no level.";
            return null;
        }
        if (Array.Find(levels.List.Buildings, b => Same(b.Name, building)) is not { } found)
        {
            problem = $"There is no building named {building.Trim()}.";
            return null;
        }
        if (Array.Find(found.Levels, l => Same(l.Name, level)) is not { } named || levels.Place(named.Id) is not { } place)
        {
            problem = $"Building {found.Name} has no level named {level.Trim()}.";
            return null;
        }
        return place;
    }

    /// <summary>The name as a choice shows it: the building and the level.</summary>
    public static string Label(Building building, Level level) => $"{building.Name}: {level.Name}";

    internal static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
