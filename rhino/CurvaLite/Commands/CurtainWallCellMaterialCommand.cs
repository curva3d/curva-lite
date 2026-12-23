using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Changes some cells of one curtain wall. Click the cells, press Enter, then name a material for their panels, or
/// <c>Empty</c> for no panel, <c>Grid</c> for panes with bars between them, or <c>OnePanel</c> to undo both. The choice
/// counts for that curtain wall only. <c>AsStyle</c> gives the cells the material of the style again.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5e")]
public sealed class CurtainWallCellMaterialCommand : Command
{
    private const string AsStyle = "AsStyle", AllAsStyle = "AllAsStyle", Empty = "Empty", Grid = "Grid", OnePanel = "OnePanel";

    /// <inheritdoc/>
    public override string EnglishName => "CurtainWallCellMaterial";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (ObjectPicking.One(doc, ObjectKind.CurtainWall) is not { } wall || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        if (doc.Objects.FindId(wall) is not InstanceObject instance)
        {
            return Result.Failure;
        }
        List<int[]> cells = [];
        if (!Click(doc, model, wall, instance, cells, out bool resetAll))
        {
            return Result.Cancel;
        }
        if (resetAll)
        {
            model.Edit(Edit(wall, [], null));
            doc.Views.Redraw();
            RhinoApp.WriteLine("Every cell has the material of the style again.");
            return Result.Success;
        }
        if (cells.Count == 0)
        {
            return Result.Cancel;
        }
        ProfileChoice[] materials = model.Core.WindowChoices().Materials;
        if (Choose(materials) is not { } chosen)
        {
            return Result.Cancel;
        }
        if (chosen is Empty or Grid or OnePanel)
        {
            (int Across, int Up)? panes = null;
            if (chosen == Grid)
            {
                if (AskPanes() is not { } asked)
                {
                    return Result.Cancel;
                }
                panes = asked;
            }
            model.Edit(Shapes(wall, cells, chosen == Empty, panes));
        }
        else
        {
            model.Edit(Edit(wall, cells, chosen == AsStyle ? null : chosen));
        }
        doc.Views.Redraw();
        RhinoApp.WriteLine($"{cells.Count} cell{(cells.Count == 1 ? string.Empty : "s")} changed.");
        return Result.Success;
    });

    private static JsonArray Numbers(List<int[]> cells) => new([.. cells.Select(c => (JsonNode)new JsonArray(c[0], c[1]))]);

    private static JsonObject Shapes(Guid wall, List<int[]> cells, bool empty, (int Across, int Up)? panes) => new()
    {
        ["do"] = "set_curtain_wall_cell_shapes",
        ["id"] = wall.ToString(),
        ["cells"] = Numbers(cells),
        ["empty"] = empty,
        ["grid"] = panes is { } p ? new JsonArray(p.Across, p.Up) : null,
    };

    /// <summary>Asks how many panes a cell has across and up. Null when the user stops.</summary>
    private static (int Across, int Up)? AskPanes()
    {
        int across = 2, up = 1;
        return Ask("Panes across", ref across) && Ask("Panes up", ref up) ? (across, up) : null;

        static bool Ask(string prompt, ref int count)
        {
            using GetInteger get = new();
            get.SetCommandPrompt(prompt);
            get.SetDefaultInteger(count);
            get.SetLowerLimit(1, false);
            get.SetUpperLimit(10, false);
            get.AcceptNothing(true);
            GetResult result = get.Get();
            count = result == GetResult.Number ? get.Number() : count;
            return result is GetResult.Number or GetResult.Nothing;
        }
    }

    private static JsonObject Edit(Guid wall, List<int[]> cells, string? material) => new()
    {
        ["do"] = "set_curtain_wall_cells",
        ["id"] = wall.ToString(),
        ["cells"] = Numbers(cells),
        ["material"] = material,
    };

    /// <summary>Asks for cells until Enter. Where the user clicks is taken onto the plane of the curtain wall, in any view.</summary>
    private static bool Click(RhinoDoc doc, DocumentModel model, Guid wall, InstanceObject instance, List<int[]> cells, out bool resetAll)
    {
        Transform place = instance.InstanceXform;
        Point3d origin = place * Point3d.Origin;
        Vector3d along = place * Vector3d.XAxis;
        Plane plane = new(origin, along, Vector3d.ZAxis);
        resetAll = false;
        while (true)
        {
            using GetPoint get = new();
            get.SetCommandPrompt(cells.Count == 0 ? "Click a cell" : $"Click another cell ({cells.Count} chosen), or press Enter");
            get.Constrain(plane, false);
            get.AcceptNothing(true);
            get.AddOption(AllAsStyle);
            switch (get.Get())
            {
                case GetResult.Point:
                    double[] at = model.Units.Metres(get.Point());
                    if (model.Core.CurtainWallCell(wall, at) is { } cell && !cells.Any(c => c[0] == cell[0] && c[1] == cell[1]))
                    {
                        cells.Add(cell);
                    }
                    break;
                case GetResult.Option:
                    resetAll = true;
                    return true;
                case GetResult.Nothing:
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>Asks for a material by its name. Null when the user stops.</summary>
    private static string? Choose(ProfileChoice[] materials)
    {
        using GetOption get = new();
        get.SetCommandPrompt("Material of these cells, or what they are");
        Dictionary<int, string> keys = [];
        foreach (string option in (string[])[AsStyle, Empty, Grid, OnePanel])
        {
            keys[get.AddOption(option)] = option;
        }
        foreach (ProfileChoice material in materials)
        {
            keys[get.AddOption(material.Key)] = material.Key;
        }
        return get.Get() == GetResult.Option ? keys[get.OptionIndex()] : null;
    }
}
