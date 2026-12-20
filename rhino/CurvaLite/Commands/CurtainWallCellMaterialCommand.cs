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
/// Gives the panels of some cells of one curtain wall another material. Click the cells, press Enter, then name the material.
/// The choice counts for that curtain wall only. <c>AsStyle</c> gives the cells the material of the style again.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5e")]
public sealed class CurtainWallCellMaterialCommand : Command
{
    private const string AsStyle = "AsStyle", AllAsStyle = "AllAsStyle";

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
        model.Edit(Edit(wall, cells, chosen == AsStyle ? null : chosen));
        doc.Views.Redraw();
        RhinoApp.WriteLine($"{cells.Count} cell{(cells.Count == 1 ? string.Empty : "s")} changed.");
        return Result.Success;
    });

    private static JsonObject Edit(Guid wall, List<int[]> cells, string? material) => new()
    {
        ["do"] = "set_curtain_wall_cells",
        ["id"] = wall.ToString(),
        ["cells"] = new JsonArray([.. cells.Select(c => (JsonNode)new JsonArray(c[0], c[1]))]),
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
        get.SetCommandPrompt("Material of these cells");
        Dictionary<int, string> keys = [];
        keys[get.AddOption(AsStyle)] = AsStyle;
        foreach (ProfileChoice material in materials)
        {
            keys[get.AddOption(material.Key)] = material.Key;
        }
        return get.Get() == GetResult.Option ? keys[get.OptionIndex()] : null;
    }
}
