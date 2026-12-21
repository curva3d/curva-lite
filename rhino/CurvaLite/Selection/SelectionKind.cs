using CurvaLite.Drawings;
using Rhino.DocObjects;

namespace CurvaLite.Selection;

/// <summary>
/// A kind of object that the select commands can pick out: what it is called, and how to tell that an object is one.
/// Every kind that Curva Lite has is here once, so the commands and the "same kind" command share one list.
/// </summary>
/// <param name="Singular">The name of one, for the command line, in lower case.</param>
/// <param name="Is">Whether an object of the model is of this kind.</param>
internal sealed record SelectionKind(string Singular, Func<DocumentModel, RhinoObject, bool> Is)
{
    /// <summary>The name of more than one, for the command line.</summary>
    public string Plural => Singular == "furniture" ? Singular : Singular + "s";

    public static readonly SelectionKind Wall = OfModel("wall", ObjectKind.Wall);
    public static readonly SelectionKind CurtainWall = OfModel("curtain wall", ObjectKind.CurtainWall);
    public static readonly SelectionKind Beam = OfModel("beam", ObjectKind.Beam);
    public static readonly SelectionKind Column = OfModel("column", ObjectKind.Column);
    public static readonly SelectionKind Door = OfModel("door", ObjectKind.Door);
    public static readonly SelectionKind Window = OfModel("window", ObjectKind.Window);
    public static readonly SelectionKind Opening = OfModel("opening", ObjectKind.Opening);
    public static readonly SelectionKind Stair = OfModel("stair", ObjectKind.Stair);
    public static readonly SelectionKind Railing = OfModel("railing", ObjectKind.Railing);
    public static readonly SelectionKind Slab = OfModel("slab", ObjectKind.Slab);
    public static readonly SelectionKind Roof = OfModel("roof", ObjectKind.Roof);
    public static readonly SelectionKind Space = OfModel("space", ObjectKind.Space);
    public static readonly SelectionKind Tag = OfModel("tag", ObjectKind.Tag);
    public static readonly SelectionKind Guide = OfModel("guide", ObjectKind.Guide);
    public static readonly SelectionKind SectionLine = OfModel("section line", ObjectKind.Section);
    public static readonly SelectionKind Furniture = OfModel("furniture", ObjectKind.Furniture);
    public static readonly SelectionKind Element = OfModel("element", ObjectKind.Element);
    public static readonly SelectionKind Annotation = OfModel("annotation", ObjectKind.Annotation);

    public static readonly SelectionKind Table = new("table", (_, item) => PlacedTable.Of(item) is not null);
    public static readonly SelectionKind PlanDrawing = new("plan drawing", (_, item) => PlacedDrawing.Of(item) is { } d && d.Record.IsPlan);
    public static readonly SelectionKind SectionDrawing = new("section drawing", (_, item) => PlacedDrawing.Of(item) is { } d && d.Record.Kind == "section");
    public static readonly SelectionKind OpeningElevation = new("opening elevation", (_, item) => PlacedDrawing.Of(item) is { } d && d.Record.IsElevation);

    /// <summary>Every kind, in the order of the commands.</summary>
    public static readonly SelectionKind[] All =
    [
        Wall, CurtainWall, Beam, Column, Door, Window, Opening, Stair, Railing, Slab, Roof, Space, Tag, Guide, SectionLine,
        Furniture, Element, Annotation,
        Table, PlanDrawing, SectionDrawing, OpeningElevation,
    ];

    /// <summary>The kind of an object of Curva Lite, or null when it is none.</summary>
    public static SelectionKind? Of(DocumentModel model, RhinoObject item) => All.FirstOrDefault(kind => kind.Is(model, item));

    private static SelectionKind OfModel(string singular, ObjectKind kind) =>
        new(singular, (model, item) => model.Get(item.Id)?.Kind == kind);
}
