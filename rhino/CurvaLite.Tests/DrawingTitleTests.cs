using CurvaLite.Core;
using System.Text.Json.Nodes;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The own fields of a drawing, in its title, and where the title lies.</summary>
public sealed class DrawingTitleTests : DrawingsTest
{
    private static void DefineSheet() => OnRhino.Do(() => Models.For(Doc).Fields.Write(JsonNode.Parse(
        """{"defs":[{"name":"Sheet","category":"General","kind":"text","description":"","objects":[],"layers":[]}],"values":{"Sheet":"S"}}""")));

    private static int Letters(Guid plan) => Parts(plan, PartKind.Title).Count();

    [Test]
    public void ADrawingHasTheOwnFieldsOfTheFileAndItsTitleShowsThem()
    {
        DefineSheet();
        Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 3, 20, 0);
        OnRhino.Do(() => DrawingMaker.Change(Doc, [Placed(plan)], "title", JsonValue.Create("%<parameters[\"Sheet\"]>%")));
        Assert.That(Letters(plan), Is.EqualTo(1), "the starting value of the file, S, until the drawing has its own");
        OneAction(() => InPage(plan, p =>
        {
            Assert.That(p.Fields.Values.Keys, Is.EqualTo(new[] { "Sheet" }));
            p.Fields.Type("Sheet", "A-101");
        }));
        Assert.That(Letters(plan), Is.GreaterThan(3));
        InPage(plan, p => Assert.That(p.Fields.Values["Sheet"], Is.EqualTo("A-101")));
        OneAction(() => InPage(plan, p => p.Fields.Type("Sheet", "")));
        Assert.That(Letters(plan), Is.EqualTo(1), "an empty box gives the value of the file back");
    }

    [Test]
    public void TheOffsetOfATitleMovesItAndItsControlPointsAreNotOnTheCorners()
    {
        Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 3, 20, 0);
        BoundingBox before = Parts(plan, PartKind.Title).Select(p => p.GetBoundingBox(true)).Aggregate(BoundingBox.Empty, BoundingBox.Union);
        OneAction(() => OnRhino.Do(() => DrawingMaker.Change(Doc, [Placed(plan)], "title_offset", new JsonArray(1.0, -0.5))));
        BoundingBox after = Parts(plan, PartKind.Title).Select(p => p.GetBoundingBox(true)).Aggregate(BoundingBox.Empty, BoundingBox.Union);
        Assert.That((after.Min.X - before.Min.X, after.Min.Y - before.Min.Y), Is.EqualTo((1.0, -0.5)).Within(1e-6));
        OnRhino.Do(() =>
        {
            Display.Handle[] handles = BlockMove.Of(Placed(plan), true);
            Assert.That(handles.Select(h => h.Kind), Is.EqualTo(new[] { Display.HandleKind.DrawingPlace, Display.HandleKind.DrawingTitle }));
            Point3d[] corners = Placed(plan).Corners();
            Assert.That(corners.Select(c => c.DistanceTo(handles[0].Place)), Is.All.GreaterThan(0.5), "the place is the middle of the left edge");
            Assert.That(handles[1].Place.DistanceTo(Placed(plan).Block.InstanceXform * new Point3d(after.Min.X, after.Max.Y, 0)), Is.LessThan(1e-6), "the title: its top left");
        });
    }

    private static double TitleWidth(Guid plan) => OnRhino.Get(() =>
    {
        BoundingBox box = Parts(plan, PartKind.Title).Select(p => p.GetBoundingBox(true)).Aggregate(BoundingBox.Empty, BoundingBox.Union);
        return box.Max.X - box.Min.X;
    });

    private static readonly FieldDefinition Phase = new("Phase", "General", "text", "", [], []);

    [Test]
    public void TheTitleReadsTheValueOfTheDrawingThenOfItsStyleThenOfTheFile()
    {
        DefineSheet();
        Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 3, 20, 0);
        OnRhino.Do(() =>
        {
            using DrawingStylesWindow window = new(Doc, StylesOf.Plan);
            Assert.That(window.FieldList.Add(Phase), Is.Null);
            Assert.That(window.FieldList.Type("Phase", "PHASE-ONE-LONG"), Is.Null);
            window.Write();
        });
        OnRhino.Do(() => DrawingMaker.Change(Doc, [Placed(plan)], "title", JsonValue.Create("%<parameters[\"Phase\"]>%")));
        double none = TitleWidth(plan);
        OnRhino.Do(() => DrawingMaker.Change(Doc, [Placed(plan)], "drawing_style", StyleLists.Find(Doc, StylesOf.Plan, "Default")));
        double ofStyle = TitleWidth(plan);
        Assert.That(ofStyle, Is.GreaterThan(none + 0.5), "the value of the style");
        OneAction(() => InPage(plan, p =>
        {
            Assert.That(p.Fields.Values.Keys, Does.Contain("Phase"), "the fields of the style are on the page");
            p.Fields.Type("Phase", "P");
        }));
        Assert.That(TitleWidth(plan), Is.LessThan(ofStyle), "the value of the drawing comes first");
    }

    [Test]
    public void ASectionLineStyleHasOwnFieldsAndTheirValues()
    {
        OnRhino.Do(() =>
        {
            using DrawingStylesWindow window = new(Doc, StylesOf.Section);
            Assert.That(window.FieldList.Add(Phase), Is.Null);
            Assert.That(window.FieldList.Type("Phase", "Draft"), Is.Null);
            window.Write();
        });
        JsonObject style = StyleLists.Find(Doc, StylesOf.Section, "Default")!.AsObject();
        Assert.That(style["fields"]!["values"]!["Phase"]!.GetValue<string>(), Is.EqualTo("Draft"));
        Assert.That(style["fields"]!["defs"]!.AsArray(), Has.Count.EqualTo(1));
    }

    [Test]
    public void AFieldLimitedToSectionDrawingsHasNoValueAndNoBoxInAPlan()
    {
        OnRhino.Do(() => Models.For(Doc).Fields.Write(JsonNode.Parse(
            """{"defs":[{"name":"Sheet","category":"General","kind":"text","description":"","objects":["section drawing"],"layers":[]}],"values":{"Sheet":"A-LONG-VALUE"}}""")));
        Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 3, 20, 0);
        OnRhino.Do(() => DrawingMaker.Change(Doc, [Placed(plan)], "title", JsonValue.Create("P%<parameters[\"Sheet\"]>%")));
        double limited = TitleWidth(plan);
        InPage(plan, p => Assert.That(p.Fields.Values.Keys, Is.Empty));
        OnRhino.Do(() => DrawingMaker.Change(Doc, [Placed(plan)], "title", JsonValue.Create("P")));
        Assert.That(TitleWidth(plan), Is.EqualTo(limited).Within(1e-6));
    }
}
