using System.Text.Json;
using CurvaLite.Core;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with tables.</summary>
public abstract class TablesTest : TagsTest
{
    /// <summary>
    /// The tests were written when a new file started with the table styles Doors, Windows and Rooms. They are put in next to
    /// Openings and Spaces, so that these tests still say what they said.
    /// </summary>
    [SetUp]
    public void AddTheTableStylesOfEarlierFiles()
    {
        TableStyle[] legacy = CoreSession.Defaults.GetProperty("table_list_of_0_1_3").GetProperty("styles").Deserialize<TableStyle[]>(CoreSession.Names)!;
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Tables", [.. legacy.Select(s => Edits.AddStyle(s, ObjectKind.Table))]));
    }

    /// <summary>A new table of the panel, which has the style Openings, and then the style Doors.</summary>
    private protected static void NewDoorTable()
    {
        InPanel(p => p.New());
        ShowDoors();
    }

    private protected static void ShowDoors() => Edit(TableEdits.Change([Tables()[^1].Id], "style", "Doors"));

    /// <summary>A wall along x with doors at x = 1, 3 and 5: two of them D1 and one D2.</summary>
    private protected (Guid Wall, Guid[] Doors) ThreeDoors()
    {
        Guid wall = Wall(0, 0, 8, 0);
        Guid[] doors = [Door(1, 0), Door(3, 0), Door(5, 0)];
        Mark(doors[0], "D2");
        Mark(doors[1], "D1");
        Mark(doors[2], "D1");
        return (wall, doors);
    }

    /// <summary>Use a panel that has looked at the document once.</summary>
    private protected static void InPanel(Action<TablesPanel> use) => OnRhino.Do(() =>
    {
        using TablesPanel panel = new();
        panel.Follow(null, EventArgs.Empty);
        use(panel);
    });

    /// <summary>A column of the chosen table, row by row.</summary>
    private protected static string[] Column(TablesPanel panel, int column) => [.. panel.Showing!.Rows.Select(r => r.Cells[column])];

    private protected static Table[] Tables() => OnRhino.Get(() => Models.For(Doc).Tables.All.ToArray());

    private protected static PlacedTable[] Placed() => OnRhino.Get(() => PlacedTable.All(Doc));

    /// <summary>The filled letters of a table in the model or on a layout, where they are.</summary>
    private protected static Hatch[] Letters(PlacedTable table) => OnRhino.Get(() => table.Block.InstanceDefinition.GetObjects()
        .Select(o => o.Geometry).OfType<Hatch>().Select(h =>
        {
            Hatch moved = (Hatch)h.Duplicate();
            moved.Transform(table.Block.InstanceXform);
            return moved;
        }).ToArray());

    /// <summary>The height of the first letter of the first header: the M of Mark, a capital without a tail.</summary>
    /// <param name="table">The table.</param>
    /// <param name="text">The height of its text, in the unit of where it is.</param>
    private protected static double Capital(PlacedTable table, double text) => Letters(table)
        .Select(h => h.GetBoundingBox(true)).Where(b => b.Center.X < table.Corner.X + (1.2 * text) && b.Center.Y > table.Corner.Y - (2 * text))
        .Max(Height);

    private static double Height(BoundingBox box) => box.Max.Y - box.Min.Y;

    /// <summary>Put an object on a layer of its own.</summary>
    private protected static void OnLayer(Guid id, string layer) => OnRhino.Do(() =>
    {
        int index = Doc.Layers.FindName(layer)?.Index ?? Doc.Layers.Add(layer, System.Drawing.Color.Black);
        RhinoObject item = Doc.Objects.FindId(id);
        ObjectAttributes attributes = item.Attributes.Duplicate();
        attributes.LayerIndex = index;
        Doc.Objects.ModifyAttributes(item, attributes, true);
    });
}
