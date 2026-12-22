using CurvaLite.Model;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Where the time of changing one wall goes, for a wall of one layer and one with four (see <see cref="SpeedTests"/>).</summary>
public sealed class SpeedPartsTests : SpeedTest
{
    [TestCase("Generic 300 mm")]
    [TestCase("Outside wall 350 mm")]
    public void WhatChangingOneWallCosts(string style)
    {
        Guid middle = MakeModel(style);
        System.Text.Json.Nodes.JsonObject End(int i) => Core.Edits.MoveWallEnd(middle, "end", [12, 15 + (i * 0.011)]);
        int walls = 0, doors = 0, parts = 0;
        // The core and its answer, without anything of Rhino.
        Measure("The core: the edit tried, with its answer read", i => OnRhino.Get(() => Time(() =>
        {
            Core.Changes changes = Models.Find(Doc)!.Core.Trial([End(i)]);
            (walls, doors, parts) = (changes.Walls.Length, changes.Doors.Length, changes.Walls.Sum(w => w.Parts.Length));
        })));
        TestContext.Out.WriteLine($"{style}: {walls} walls and {doors} doors are written again, with {parts} solids of layers");
        // The solids of all of them, one object after the other, with their meshes. Nothing is added to the document.
        Measure("Making the solids and their looks", i => OnRhino.Get(() =>
        {
            DocumentModel model = Models.Find(Doc)!;
            Core.Changes changes = model.Core.Trial([End(i)]);
            return Time(() => new BlockWriter(model).Shown(changes, int.MaxValue));
        }));
        Measure("The whole edit, with blocks, records and undo", i => OnRhino.Get(() => Time(() =>
            Models.Find(Doc)!.EditAsAction("End", End(i + 1)))));
        AssertRight();
    }
}
