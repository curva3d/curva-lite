using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;

namespace CurvaLite.Tests;

/// <summary>Which layers walls and doors are on.</summary>
public sealed class LayerTests : RhinoTest
{
    private static string LayerOf(Guid id) => OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(id).Attributes.LayerIndex].FullPath);

    private static string[] Layers() => OnRhino.Get(() => Doc.Layers.Where(l => !l.IsDeleted).Select(l => l.FullPath).ToArray());

    private static string Current() => OnRhino.Get(() => Doc.Layers.CurrentLayer.FullPath);

    private static int Add(Layer layer) => OnRhino.Get(() => Doc.Layers.Add(layer));

    [Test]
    public void TheFirstObjectMakesItsLayerInTheSameStep()
    {
        string current = Current();
        Assert.That(Layers(), Has.None.EqualTo("Walls").And.None.EqualTo("Doors"));
        // One undo takes the layer back too: the layers are part of what is compared.
        OneAction(() => Type("_-Wall 0,0 4,0 _Enter _Enter"));
        Assert.That(Layers(), Has.One.EqualTo("Walls").And.None.EqualTo("Doors"));
        OneAction(() => Type($"_-Door {DoorSize} 2,0 2,1 _Enter"));
        Assert.That(Layers(), Has.One.EqualTo("Walls").And.One.EqualTo("Doors"));
        Assert.That(LayerOf(Ids(ObjectKind.Wall).Single()), Is.EqualTo("Walls"));
        Assert.That(LayerOf(Ids(ObjectKind.Door).Single()), Is.EqualTo("Doors"));
        Assert.That(Current(), Is.EqualTo(current));
    }

    [Test]
    public void EveryWallOfARunIsOnTheLayerWhateverIsCurrent()
    {
        int other = Add(new Layer { Name = "Other" });
        OnRhino.Do(() => Doc.Layers.SetCurrentLayerIndex(other, true));
        OneAction(() => Type("_-Wall 0,0 4,0 4,3 0,3 _Enter _Enter"));
        Assert.That(Ids(ObjectKind.Wall).Select(LayerOf), Is.EqualTo(new[] { "Walls", "Walls", "Walls" }));
        Assert.That(Current(), Is.EqualTo("Other"));
    }

    [Test]
    public void LayersAreMadeAgainAfterUndo()
    {
        Type("_-Wall 0,0 4,0 _Enter _Enter");
        Type("_Undo");
        Assert.That(Layers(), Has.None.EqualTo("Walls"));
        OneAction(() => Type("_-Wall 0,0 4,0 _Enter _Enter"));
        Assert.That(Layers(), Has.One.EqualTo("Walls"));
    }

    [Test]
    public void AnExistingLayerIsUsedAsItIs()
    {
        int walls = Add(new Layer { Name = "walls", Color = System.Drawing.Color.Red, IsLocked = true });
        int doors = Add(new Layer { Name = "Doors", Color = System.Drawing.Color.Blue, IsVisible = false });
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Assert.That((LayerOf(wall), LayerOf(door)), Is.EqualTo(("walls", "Doors")));
        OnRhino.Do(() =>
        {
            Layer w = Doc.Layers[walls];
            Layer d = Doc.Layers[doors];
            Assert.That((w.Name, w.Color.ToArgb(), w.IsLocked), Is.EqualTo(("walls", System.Drawing.Color.Red.ToArgb(), true)));
            Assert.That((d.Color.ToArgb(), d.IsVisible), Is.EqualTo((System.Drawing.Color.Blue.ToArgb(), false)));
        });
        AssertVolume(wall, FourMetreWall - DoorOpening);
    }

    [Test]
    public void ASublayerWithTheNameIsNotTheLayer()
    {
        int house = Add(new Layer { Name = "House" });
        Add(new Layer { Name = "Walls", ParentLayerId = OnRhino.Get(() => Doc.Layers[house].Id) });
        Assert.That(LayerOf(Wall(0, 0, 4, 0)), Is.EqualTo("Walls"));
    }

    [Test]
    public void ADeletedLayerIsMadeAgain()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Select(wall);
        Type("_Delete");
        OnRhino.Do(() => Assert.That(Doc.Layers.Delete(Doc.Layers.FindByFullPath("Walls", -1), true), Is.True));
        Assert.That(LayerOf(Wall(0, 0, 4, 0)), Is.EqualTo("Walls"));
    }

    [Test]
    public void AnObjectStaysOnTheLayerThatTheUserGaveIt()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Add(new Layer { Name = "Other" });
        Select(wall, door);
        OneAction(() => Type("_-ChangeLayer Other"));
        Select(door);
        OneAction(() => Type("_Move 0,0 0.5,0"));
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,1"));
        Wall(4, 1, 4, 4);
        OneAction(() => OnRhino.Do(() =>
            Models.Find(Doc)!.EditAsAction("Height", Core.Edits.Change(ObjectKind.Wall, [wall], "height", 3))));
        Assert.That((LayerOf(wall), LayerOf(door)), Is.EqualTo(("Other", "Other")));
        Select(wall, door);
        OneAction(() => Type("_Copy 0,0 0,10 _Enter"));
        Assert.That(Ids(ObjectKind.Door).Select(LayerOf), Is.All.EqualTo("Other"));
    }
}
