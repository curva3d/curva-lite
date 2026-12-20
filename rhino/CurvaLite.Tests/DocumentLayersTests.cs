using CurvaLite.Core;
using NUnit.Framework;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>The Document Properties page that chooses the layer of each kind of new object.</summary>
public sealed class DocumentLayersTests : RhinoTest
{
    [Test]
    public void WithoutAChoiceTheLayersAreThoseOfToday()
    {
        OnRhino.Do(() =>
        {
            Assert.That(HomeLayerChoice.Chosen(Doc), Is.Empty);
            Assert.That(HomeLayerChoice.NameOf(Doc, ObjectKind.Wall), Is.EqualTo("Walls"));
            int layer = HomeLayers.For(Doc, ObjectKind.Wall);
            Assert.That(Doc.Layers[layer].Name, Is.EqualTo("Walls"));
        });
    }

    [Test]
    public void AChosenLayerIsUsedForNewObjectsAndTakenAwayAgain()
    {
        OnRhino.Do(() =>
        {
            HomeLayerChoice.Save(Doc, new Dictionary<ObjectKind, string> { [ObjectKind.Wall] = "Plan walls", [ObjectKind.Door] = "Doors" });
            Assert.That(HomeLayerChoice.NameOf(Doc, ObjectKind.Wall), Is.EqualTo("Plan walls"));
            Assert.That(Doc.Layers[HomeLayers.For(Doc, ObjectKind.Wall)].Name, Is.EqualTo("Plan walls"));
            Assert.That(HomeLayerChoice.Chosen(Doc).ContainsKey("door"), Is.False, "a choice of today's name is not kept");
            HomeLayerChoice.Save(Doc, new Dictionary<ObjectKind, string> { [ObjectKind.Wall] = " " });
            Assert.That(HomeLayerChoice.NameOf(Doc, ObjectKind.Wall), Is.EqualTo("Walls"));
        });
    }
}
