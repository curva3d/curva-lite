using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Sets the active view to a level: a top view cut at the level, as the Levels panel's floor plan does, or back to the model.
/// A level is picked by a click on its mark in a front, back, left or right view, or from two lists, one of buildings and one of
/// levels. In a script it is given by the name of its building and its level. Enter without a choice means Level.
/// </summary>
[System.Runtime.InteropServices.Guid("2a66f12a-e6ac-492e-bbbe-53c5a259a5ae")]
public sealed class SetLevelViewCommand : Command
{
    private const string LevelWord = "Level", ModelWord = "Model", ListWord = "List";

    /// <inheritdoc/>
    public override string EnglishName => "SetLevelView";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (doc.Views.ActiveView is not { } view)
        {
            RhinoApp.WriteLine("There is no view to change.");
            return Result.Failure;
        }
        if (view is RhinoPageView { PageIsActive: true })
        {
            RhinoApp.WriteLine("Choose a view of the model first. This is a layout.");
            return Result.Failure;
        }
        GetOption choice = new();
        choice.SetCommandPrompt("Set the view to a level or to the model. Enter for Level");
        choice.AddOption(LevelWord);
        int modelNumber = choice.AddOption(ModelWord);
        choice.AcceptNothing(true);
        GetResult answer = choice.Get();
        if (answer == GetResult.Cancel)
        {
            return Result.Cancel;
        }
        // Enter takes Level, as the prompt says. The model option is compared with the number that AddOption gave it.
        if (answer == GetResult.Option && choice.OptionIndex() == modelNumber)
        {
            Model(doc, view);
            return Result.Success;
        }

        FileLevels levels = LevelStore.Of(doc);
        LevelPlace? place = mode == RunMode.Interactive ? AskInView(doc, view, levels) : AskByName(levels);
        if (place is null)
        {
            return Result.Cancel;
        }
        Show(doc, view, place);
        return Result.Success;
    });

    /// <summary>Make the view a floor plan with the cut of a level. Its current level is that one, as the panel does it.</summary>
    internal static void Show(RhinoDoc doc, RhinoView view, LevelPlace place)
    {
        RhinoViewport viewport = view.ActiveViewport;
        LevelViews.MakeCurrent(doc, viewport, place);
        LevelViews.MakePlan(doc, viewport, place);
        doc.Views.Redraw();
    }

    /// <summary>Back to the model: nothing is cut and every level is shown. A plan becomes a perspective again.</summary>
    internal static void Model(RhinoDoc doc, RhinoView view)
    {
        RhinoViewport viewport = view.ActiveViewport;
        LevelViews.Edit(doc, viewport, ViewEdits.ShowAll());
        if (LevelViews.IsPlan(viewport))
        {
            viewport.SetProjection(DefinedViewportProjection.Perspective, "Perspective", true);
        }
        doc.Views.Redraw();
    }

    /// <summary>
    /// The level picked from two lists: first the building, then its level. The lists are Rhino's list box, with plain names.
    /// <paramref name="ask"/> shows a list and returns the item chosen, or null when the user cancels.
    /// </summary>
    internal static LevelPlace? PickFromLists(FileLevels levels, Func<string, List<string>, string?> ask)
    {
        List<string> buildings = [.. levels.List.Buildings.Select(b => b.Name)];
        if (buildings.Count == 0)
        {
            RhinoApp.WriteLine("This file has no level.");
            return null;
        }
        if (ask("Building", buildings) is not { } building)
        {
            return null;
        }
        Building chosen = Array.Find(levels.List.Buildings, b => LevelNames.Same(b.Name, building))!;
        List<string> names = [.. chosen.Levels.Where(l => levels.Place(l.Id) is not null).Select(l => l.Name)];
        if (names.Count == 0)
        {
            RhinoApp.WriteLine($"Building {chosen.Name} has no level.");
            return null;
        }
        if (ask("Level", names) is not { } level)
        {
            return null;
        }
        return LevelNames.Find(levels, chosen.Name, level, out string? problem) ?? Say(problem);
    }

    private static LevelPlace? Say(string? problem)
    {
        RhinoApp.WriteLine(problem ?? "There is no such level.");
        return null;
    }

    /// <summary>A click on a level mark, or the lists when the user asks for them.</summary>
    private static LevelPlace? AskInView(RhinoDoc doc, RhinoView view, FileLevels levels)
    {
        while (true)
        {
            GetPoint pick = new();
            pick.SetCommandPrompt($"Click a level mark in a front, back, left or right view, or type {ListWord} for the lists");
            pick.AddOption(ListWord);
            GetResult answer = pick.Get();
            if (answer == GetResult.Option)
            {
                return PickFromLists(levels, (title, items) => Rhino.UI.Dialogs.ShowListBox("Set level view", title, items) as string);
            }
            if (answer != GetResult.Point)
            {
                return null;
            }
            LevelPlace? hit = LevelMarkRules.Nearest(doc, view.ActiveViewport, view.ActiveViewport.WorldToClient(pick.Point()));
            if (hit is not null)
            {
                return hit;
            }
            RhinoApp.WriteLine("No level mark is there. Click one in a front, back, left or right view.");
        }
    }

    /// <summary>In a script: the building and the level by name, which may have spaces.</summary>
    private static LevelPlace? AskByName(FileLevels levels)
    {
        GetString building = new();
        building.SetCommandPrompt("Building name");
        if (building.GetLiteralString() != GetResult.String)
        {
            return null;
        }
        GetString level = new();
        level.SetCommandPrompt("Level name");
        if (level.GetLiteralString() != GetResult.String)
        {
            return null;
        }
        // A name typed in quotes keeps them, so they are taken off here.
        string Name(GetString text) => text.StringResult().Trim().Trim('"');
        return LevelNames.Find(levels, Name(building), Name(level), out string? problem) ?? Say(problem);
    }
}
