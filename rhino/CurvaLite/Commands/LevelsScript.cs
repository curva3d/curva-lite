using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// <c>-Levels</c>: everything that the panel does, from the command line. It asks for one thing after another until Enter.
/// Names are those in the list, as <c>Level</c> or <c>Building/Level</c>. Lengths are in the unit of the model.
/// </summary>
internal static class LevelsScript
{
    private static readonly string[] Actions =
    [
        "List", "AddBuilding", "AddLevel", "AddLevels", "AddSubLevel", "Duplicate", "Change", "Delete",
        "Boundary", "ShowBuilding", "IsolateBuilding", "Isolate", "ShowAll", "Environment",
    ];

    private static readonly string[] Properties = ["Name", "Elevation", "Height", "CutPlaneHeight", "TopOffset", "BottomOffset", "Linked"];

    public static Result Run(RhinoDoc doc)
    {
        // What is in the list comes first, as before.
        if (!Guard.Run(() => List(doc, LevelStore.Of(doc))))
        {
            return Result.Failure;
        }
        while (true)
        {
            GetOption go = new();
            go.SetCommandPrompt("Levels. Choose what to do, or press Enter to finish");
            go.AcceptNothing(true);
            Dictionary<int, string> chosen = Actions.ToDictionary(a => go.AddOption(a), a => a);
            GetResult result = go.Get();
            if (result != GetResult.Option)
            {
                return result == GetResult.Nothing ? Result.Success : Result.Cancel;
            }
            string action = chosen[go.Option().Index];
            if (!Guard.Run(() => Do(doc, action)))
            {
                return Result.Failure;
            }
        }
    }

    private static void Do(RhinoDoc doc, string action)
    {
        FileLevels levels = LevelStore.Of(doc);
        switch (action)
        {
            case "List":
                List(doc, levels);
                break;
            case "AddBuilding":
                LevelStore.Edit(doc, LevelEdits.AddBuilding(Guid.NewGuid()));
                break;
            case "AddLevel" when Ask(doc, "Building") is { } b:
                LevelStore.Edit(doc, LevelEdits.AddLevel(Guid.NewGuid(), b.Building.Id));
                break;
            case "AddLevels":
                AddLevels(doc);
                break;
            case "AddSubLevel" when Ask(doc, "Level to put it in") is { Level: { } parent }:
                LevelActions.AddSubLevel(doc, parent.Id);
                break;
            case "Duplicate" when Ask(doc, "Building or level") is { } d:
                _ = d.Level is { } level ? LevelActions.DuplicateLevel(doc, level.Id) : LevelActions.DuplicateBuilding(doc, d.Building.Id);
                break;
            case "Change" when Ask(doc, "Level or building") is { } c:
                Change(doc, c.Building, c.Level);
                break;
            case "Delete" when Ask(doc, "Building or level") is { } x:
                LevelStore.Edit(doc, x.Level is { } l ? LevelEdits.DeleteLevel(l.Id) : LevelEdits.DeleteBuilding(x.Building.Id));
                break;
            case "Boundary" when Ask(doc, "Building") is { } o:
                LevelActions.PendingBuilding = o.Building.Id;
                RhinoApp.RunScript("_BuildingBoundary", false);
                break;
            case "ShowBuilding" when Ask(doc, "Building") is { } s:
                View(doc, ViewEdits.ShowBuilding(s.Building.Id));
                break;
            case "IsolateBuilding" when Ask(doc, "Building") is { } i:
                View(doc, ViewEdits.IsolateBuilding(i.Building.Id));
                break;
            case "Isolate" when Ask(doc, "Level") is { Level: { } only }:
                View(doc, ViewEdits.Isolate(only.Id));
                break;
            case "ShowAll":
                View(doc, ViewEdits.ShowAll());
                break;
            case "Environment":
                LevelActions.SetOutside(doc, LevelViews.IsOutsideHidden(doc.Views.ActiveView!.ActiveViewport));
                break;
            default:
                RhinoApp.WriteLine("Nothing was chosen.");
                break;
        }
    }

    private static void View(RhinoDoc doc, JsonObject edit) => LevelViews.Edit(doc, doc.Views.ActiveView!.ActiveViewport, edit);

    private static void List(RhinoDoc doc, FileLevels levels)
    {
        foreach (Building building in levels.List.Buildings)
        {
            RhinoApp.WriteLine($"{building.Name}: {SettingField.ShowExactly(building.Elevation, doc)}" + (building.Boundary is null ? "" : ", with a boundary"));
            foreach (Level level in building.Levels)
            {
                string inside = level.Parent is null ? "" : " (sub-level)";
                RhinoApp.WriteLine($"  {level.Name}{inside}: {SettingField.ShowExactly(level.Elevation, doc)}, offsets {level.TopOffset:0.###} and {level.BottomOffset:0.###} m"
                    + (level.Linked ? ", linked" : ""));
            }
        }
    }

    private static (Building Building, Level? Level)? Ask(RhinoDoc doc, string what)
    {
        string text = "";
        if (RhinoGet.GetString($"{what}, as Name or Building/Name", false, ref text) != Result.Success)
        {
            return null;
        }
        return LevelActions.Named(doc, text) ?? throw new CoreException($"“{text}” is not in the list.");
    }

    /// <summary>Everything in the window for several levels, as options, and then OK.</summary>
    private static void AddLevels(RhinoDoc doc)
    {
        if (Ask(doc, "Building, or the level for sub-levels") is not { } place)
        {
            return;
        }
        double scale = Units.Of(doc).Scale;
        OptionInteger count = new(1, 1, 200), first = new(1);
        OptionDouble height = new(3 * scale), cut = new(1.4 * scale), top = new(-0.35 * scale), bottom = new(-0.05 * scale), from = new(0);
        string name = "Floor %<startNumber>%";
        int direction = 0;
        while (true)
        {
            GetOption go = new();
            go.SetCommandPrompt("Levels to add. Choose a value, or press Enter to add them");
            go.AcceptNothing(true);
            go.AddOptionInteger("Number", ref count);
            go.AddOptionInteger("FirstNumber", ref first);
            go.AddOptionDouble("Height", ref height);
            go.AddOptionDouble("CutPlaneHeight", ref cut);
            go.AddOptionDouble("TopOffset", ref top);
            go.AddOptionDouble("BottomOffset", ref bottom);
            go.AddOptionDouble("StartElevation", ref from);
            go.AddOptionList("Direction", ["Up", "Down"], direction);
            int nameOption = go.AddOption("Name");
            GetResult result = go.Get();
            if (result == GetResult.Nothing)
            {
                break;
            }
            if (result != GetResult.Option)
            {
                return;
            }
            if (go.Option().Index == nameOption)
            {
                RhinoGet.GetString("Name, with %<startNumber>% where the number goes", true, ref name);
            }
            else if (go.Option().EnglishName == "Direction")
            {
                direction = go.Option().CurrentListOptionIndex;
            }
        }
        AddLevelsWindowValues values = new(place.Building.Id, place.Level?.Id, count.CurrentValue, name, first.CurrentValue,
            height.CurrentValue / scale, cut.CurrentValue / scale, top.CurrentValue / scale, bottom.CurrentValue / scale, direction == 1,
            from.CurrentValue / scale);
        LevelActions.AddLevels(doc, values);
    }

    private static void Change(RhinoDoc doc, Building building, Level? level)
    {
        string[] choices = level is null ? ["Name", "Elevation"] : Properties;
        string property = "";
        GetOption go = new();
        go.SetCommandPrompt("What to change");
        go.AddOptionList("Setting", choices, 0);
        if (go.Get() != GetResult.Option)
        {
            return;
        }
        property = choices[go.Option().CurrentListOptionIndex];
        string field = property switch
        {
            "CutPlaneHeight" => "cut_plane_height",
            "TopOffset" => "top_offset",
            "BottomOffset" => "bottom_offset",
            _ => property.ToLowerInvariant(),
        };
        string typed = "";
        if (RhinoGet.GetString($"New {property}", false, ref typed) != Result.Success)
        {
            return;
        }
        JsonNode value;
        if (field == "name")
        {
            value = typed.Trim();
        }
        else if (field == "linked")
        {
            value = typed.Trim().StartsWith('y') || typed.Trim().StartsWith('Y') || typed.Trim() == "1" || typed.Trim().StartsWith('t') || typed.Trim().StartsWith('T');
        }
        else if (SettingField.ReadLength(typed, doc, out double metres))
        {
            value = metres;
        }
        else
        {
            throw new CoreException("That is not a length.");
        }
        LevelStore.Edit(doc, level is null
            ? LevelEdits.ChangeBuilding(building.Id, field, value)
            : LevelEdits.ChangeLevel(level.Id, field, value));
    }
}
