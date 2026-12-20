using Rhino;

namespace CurvaLite;

/// <summary>
/// The two switches of the Curva Lite page in Rhino's options: the level marks and the scale symbol. Rhino keeps them with
/// the settings of the plug-in, so they are remembered for the next start.
/// </summary>
internal static class ViewSwitches
{
    internal const string MarksKey = "ShowLevelMarks", ScaleKey = "ShowScaleSymbol";

    private static PersistentSettings? Settings => Rhino.PlugIns.PlugIn.Find(typeof(CurvaLitePlugIn).Assembly)?.Settings;

    /// <summary>Whether the level marks are drawn in front, back, left and right views. On when nothing was saved.</summary>
    public static bool LevelMarks
    {
        get => Read(MarksKey);
        set => Write(MarksKey, value);
    }

    /// <summary>Whether the scale symbol is drawn in parallel views. On when nothing was saved.</summary>
    public static bool ScaleSymbol
    {
        get => Read(ScaleKey);
        set => Write(ScaleKey, value);
    }

    private static bool Read(string key) => Settings is { } settings && settings.TryGetBool(key, out bool on) ? on : true;

    private static void Write(string key, bool on) => Settings?.SetBool(key, on);
}
