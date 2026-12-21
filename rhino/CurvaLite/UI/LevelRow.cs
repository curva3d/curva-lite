using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// A building or a level as a row to edit. Typing in a cell calls <c>change</c> with what to change and its new value,
/// which is null when it cannot be read.
/// </summary>
internal sealed class LevelRow(
    Building building, Level? level, LevelPlace? place, bool isCurrent, bool isHidden, RhinoDoc doc, Action<LevelRow, string, JsonNode?> change,
    bool isSurroundings = false)
{
    public Building Building => building;

    /// <summary>The level, or null for the row of a building.</summary>
    public Level? Level => level;

    public LevelPlace? Place => place;

    public Guid Id => isSurroundings ? Guid.Empty : level?.Id ?? building.Id;

    /// <summary>The first row of the list when a building has an outline: everything outside all outlines. It has a name and the switch Visible only.</summary>
    public bool IsSurroundings => isSurroundings;

    /// <summary>The name. Levels are set in below their building.</summary>
    public string Name
    {
        get => isSurroundings ? "Surroundings" : level is null ? building.Name : (level.Parent is null ? $"     {level.Name}" : $"          {level.Name}");
        set => Set("name", value, Name, () => value.Trim());
    }

    public string Current => isCurrent ? "✓" : "";

    /// <summary>Whether the active view shows it. A building has no switch.</summary>
    public bool? Visible
    {
        get => isSurroundings ? !isHidden : level is null ? null : !isHidden;
        set => Set("visible", value, Visible);
    }

    /// <summary>Whether the objects on it move along with it.</summary>
    public bool? Linked
    {
        get => level?.Linked;
        set => Set("linked", value, Linked);
    }

    /// <summary>What is added to the elevation of a level to show it from zero. A building is always from zero.</summary>
    private double Shift => level is not null && ElevationBase.IsFromZero(doc) ? building.Elevation : 0;

    public string Elevation
    {
        get => isSurroundings ? "" : SettingField.ShowExactly(level is null ? building.Elevation : level.Elevation + Shift, doc);
        set => Set("elevation", value, Elevation, () => SettingField.ReadLength(value!, doc, out double metres) ? metres - Shift : null);
    }

    /// <summary>The distance to the next level. Empty for the top level and for a building.</summary>
    public string Height
    {
        get => place?.Height is { } height ? SettingField.ShowExactly(height, doc) : "";
        set => SetLength("height", value, Height);
    }

    public string CutPlaneHeight
    {
        get => level is null ? "" : SettingField.ShowExactly(level.CutPlaneHeight, doc);
        set => SetLength("cut_plane_height", value, CutPlaneHeight);
    }

    /// <summary>How far the upper limit of the level moves when levels are hidden. Empty for a building.</summary>
    public string TopOffset
    {
        get => level is null ? "" : SettingField.ShowExactly(level.TopOffset, doc);
        set => SetLength("top_offset", value, TopOffset);
    }

    /// <summary>The same for the lower limit.</summary>
    public string BottomOffset
    {
        get => level is null ? "" : SettingField.ShowExactly(level.BottomOffset, doc);
        set => SetLength("bottom_offset", value, BottomOffset);
    }

    private void Set(string what, bool? chosen, bool? shown)
    {
        if (chosen is { } isOn && shown is not null && chosen != shown)
        {
            change(this, what, isOn);
        }
    }

    private void SetLength(string what, string? typed, string shown) =>
        Set(what, typed, shown, () => SettingField.ReadLength(typed!, doc, out double metres) ? metres : null);

    private void Set(string what, string? typed, string shown, Func<JsonNode?> read)
    {
        if (typed is not null && typed.Trim() != shown.Trim())
        {
            change(this, what, read());
        }
    }
}
