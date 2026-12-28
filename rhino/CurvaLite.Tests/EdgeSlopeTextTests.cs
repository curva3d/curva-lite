using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>What the properties of a roof say of its edges: only those with their own angle, in order of the edge.</summary>
[TestFixture]
public sealed class EdgeSlopeTextTests
{
    [Test]
    public void NoEdgeWithItsOwnAngleSaysSo()
    {
        Assert.That(EdgeSlopeText.Of(new JsonArray()), Is.EqualTo("All edges have the slope of the roof."));
        Assert.That(EdgeSlopeText.Of(null), Is.EqualTo("All edges have the slope of the roof."));
    }

    [Test]
    public void EdgesAreShownInOrderWhetherSavedAsObjectsOrAsPairs()
    {
        JsonNode objects = JsonNode.Parse("[{\"edge\":3,\"angle\":90},{\"edge\":1,\"angle\":30}]")!;
        Assert.That(EdgeSlopeText.Of(objects), Is.EqualTo("Edge 1: 30°, Edge 3: 90°"));
        JsonNode pairs = JsonNode.Parse("[[2,45.5]]")!;
        // The panel writes numbers in the culture of the computer, as the other fields do.
        string angle = 45.5.ToString("0.######", CultureInfo.CurrentCulture);
        Assert.That(EdgeSlopeText.Of(pairs), Is.EqualTo($"Edge 2: {angle}°"));
    }
}
