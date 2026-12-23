using CurvaLite.Core;
using NUnit.Framework;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>A door and a column in a wall of a Grasshopper style: the door cuts the solid, and the column does not.</summary>
internal sealed class GrasshopperWallColumnTests : GrasshopperWallFixture
{
    [Test]
    public void AColumnInAGrasshopperWallDoesNotCutItsSolid()
    {
        NewModel(UnitSystem.Meters);
        AddStyle(solid: true);
        Guid made = Make($"_-Wall _Style {Made} 0,0 9,0 _Enter _Enter", ObjectKind.Wall);
        double whole = Volume(made, 1);
        Hole(ObjectKind.Door, 2, 0);
        double afterDoor = Volume(made, 1);
        Assert.That(afterDoor, Is.LessThan(whole - 0.5), "the door did not cut the solid");
        Column(5, 0);
        Assert.That(Volume(made, 1), Is.EqualTo(afterDoor).Within(1e-6), "the column took some of the wall");
    }
}
