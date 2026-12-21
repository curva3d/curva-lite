using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Opens the panel with the buildings and levels.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a06")]
public sealed class LevelsCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Levels";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        if (mode == RunMode.Interactive)
        {
            Places.OpenPanel(typeof(LevelsPanel));
            return Result.Success;
        }
        // A script cannot use a panel, so `-Levels` asks for everything on the command line.
        if (mode == RunMode.Scripted && Guard.Run(() => LevelStore.Of(doc)))
        {
            return LevelsScript.Run(doc);
        }
        try
        {
            FileLevels levels = LevelStore.Of(doc);
            foreach (Building building in levels.List.Buildings)
            {
                RhinoApp.WriteLine($"{building.Name}: {SettingField.ShowExactly(building.Elevation, doc)}");
                foreach (Level level in building.Levels)
                {
                    RhinoApp.WriteLine($"  {level.Name}: {SettingField.ShowExactly(level.Elevation, doc)}");
                }
            }
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }
}
