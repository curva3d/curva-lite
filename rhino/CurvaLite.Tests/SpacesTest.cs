using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with spaces.</summary>
public abstract class SpacesTest : PicturesTest
{
    protected const string Start = "Default", Room = "Room", Lined = "Room with lines";

    /// <summary>
    /// The tests were written when a new file started with the styles <c>Room</c> and <c>Room with lines</c>. They are put in
    /// next to the style that a file starts with now, so that these tests still say what they said.
    /// </summary>
    [SetUp]
    public void AddTheStartingStylesOfEarlierFiles()
    {
        SpaceStyle room = new(Room, new SpaceHatch("Solid", 1, 0, "#e6ebf0"), true, false, "%<name>%\\n%<area>% m²", 0.2, false, true);
        SpaceStyle lined = room with { Name = Lined, Hatch = new SpaceHatch("Hatch1", 0.4, 0, "#969696"), Border = true, HatchBelowLabel = false };
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Spaces", [Edits.AddStyle(room, ObjectKind.Space), Edits.AddStyle(lined, ObjectKind.Space)]));
    }

    /// <summary>The area of a room between walls of 0.3 m that run along these lines.</summary>
    protected const double SixByFour = 5.7 * 3.7;

    /// <summary>Four walls around a room. The lines of the walls are its sides.</summary>
    private protected Guid[] Walls(double x, double y, double width, double depth) =>
    [
        Wall(x, y, x + width, y), Wall(x + width, y, x + width, y + depth), Wall(x + width, y + depth, x, y + depth), Wall(x, y + depth, x, y),
    ];

    /// <summary>A space in the room around a point.</summary>
    private protected Guid Space(double x, double y, string options = "") =>
        Make($"_-Space {options} {Text(x)},{Text(y)} _Enter _Enter", ObjectKind.Space);

    private protected static double Area(Guid space) => Known(space).Sizes!.Area!.Value;

    /// <summary>The words of the label, without the values' places.</summary>
    private protected static string[] Label(Guid space) => [.. Known(space).Space!.Texts.Select(t => t.Text)];

    /// <summary>The parts with this name, in the model.</summary>
    private protected static GeometryBase[] PartsOf(Guid space, string name) => OnRhino.Get(() =>
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(space);
        return block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == name).Select(p =>
        {
            GeometryBase copy = p.Geometry.Duplicate();
            copy.Transform(block.InstanceXform);
            return copy;
        }).ToArray();
    });

    /// <summary>The area that the hatch of a space covers.</summary>
    private protected static double Hatched(Guid space) =>
        PartsOf(space, "Hatch").Sum(h => Brep.CreatePlanarBreps(((Hatch)h).Get3dCurves(true).Concat(((Hatch)h).Get3dCurves(false)), 1e-4)!.Sum(b => b.GetArea()));

    private protected static string[] HandleNames(Guid space)
    {
        OnRhino.Do(() =>
        {
            Doc.Objects.UnselectAll();
            Doc.Objects.Select(space);
        });
        return OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray());
    }

    private protected static void InWindow(Action<SpacesDialog, StyleDraft> use) => InWindow(ObjectKind.Space, draft => new SpacesDialog(Doc, draft), use);

    private protected static SpaceStyle StyleNamed(string name) =>
        OnRhino.Get(() => (SpaceStyle)StyleStore.AllOf(Doc, ObjectKind.Space).Single(s => s.Name == name));
}
