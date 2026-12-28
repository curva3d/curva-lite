using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>A level state: what a view hides of the levels, kept under a name.</summary>
/// <param name="Name">Its name. No other state has it.</param>
/// <param name="Hidden">The levels, sub-levels and buildings that are hidden.</param>
/// <param name="IsOutsideHidden">Whether the surroundings are hidden.</param>
internal sealed record LevelState(string Name, Guid[] Hidden, bool IsOutsideHidden);

/// <summary>
/// The level states of a file and the switch that keeps all views the same. Both are texts of the document, which Rhino saves in
/// the file. Nothing is saved until the first state or the switch is used.
/// </summary>
internal static class LevelStates
{
    private const string StatesKey = "CurvaLiteLevelStates", AllViewsKey = "CurvaLiteAllViews";

    /// <summary>The states, in the order they were made. None when the saved text cannot be read: see <see cref="Unreadable"/>.</summary>
    public static LevelState[] All(RhinoDoc doc) => Read(doc) ?? [];

    /// <summary>Whether the file has level states that cannot be read. They are left as they are, and no change is written over them.</summary>
    public static bool Unreadable(RhinoDoc doc) => Read(doc) is null;

    /// <summary>What the window says when the states cannot be read.</summary>
    internal const string CannotRead = "The level states of this file cannot be read, so they are left as they are. Update Curva Lite to use them.";

    private static LevelState[]? Read(RhinoDoc doc)
    {
        try
        {
            return doc.Strings.GetValue(StatesKey) is { Length: > 0 } text ? JsonSerializer.Deserialize<LevelState[]>(text) ?? [] : [];
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Keep what a view hides as the next state: Level state 01, 02 and so on.</summary>
    public static LevelState New(RhinoDoc doc, RhinoViewport view)
    {
        LevelState[] all = All(doc);
        int number = 1;
        while (all.Any(s => s.Name == $"Level state {number:00}"))
        {
            number++;
        }
        (Guid[] hidden, bool isOutside) = LevelViews.Seen(view);
        LevelState state = new($"Level state {number:00}", hidden, isOutside);
        Write(doc, [.. all, state]);
        return state;
    }

    /// <summary>Another name for a state. Two states cannot have the same name.</summary>
    /// <exception cref="CoreException">The name is empty or taken.</exception>
    public static void Rename(RhinoDoc doc, string name, string to)
    {
        to = to.Trim();
        LevelState[] all = All(doc);
        if (to.Length == 0 || all.Any(s => s.Name == to && s.Name != name))
        {
            throw new CoreException(to.Length == 0 ? "A level state needs a name." : $"There is a level state called “{to}” already.");
        }
        Write(doc, [.. all.Select(s => s.Name == name ? s with { Name = to } : s)]);
    }

    public static void Delete(RhinoDoc doc, string name) => Write(doc, [.. All(doc).Where(s => s.Name != name)]);

    /// <summary>Whether hiding in one view hides in all model views.</summary>
    public static bool IsForAllViews(RhinoDoc doc) => doc.Strings.GetValue(AllViewsKey) == "yes";

    /// <summary>Turn the switch on or off. Turning it on gives all other model views what the active one has.</summary>
    public static void SetForAllViews(RhinoDoc doc, bool isOn, RhinoViewport active)
    {
        Models.MustBeReadable(doc);
        doc.Strings.SetString(AllViewsKey, isOn ? "yes" : "");
        if (isOn)
        {
            LevelViews.Spread(doc, active);
        }
    }

    private static void Write(RhinoDoc doc, LevelState[] states)
    {
        if (Unreadable(doc))
        {
            throw new CoreException(CannotRead);
        }
        Models.MustBeReadable(doc);
        doc.Strings.SetString(StatesKey, states.Length == 0 ? "" : JsonSerializer.Serialize(states));
    }

}
