using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Gives the selected objects a tag beside them, or one object after the other a tag where the user clicks.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a40")]
public sealed class TagCommand : Command
{
    private const string AtPoint = "Point";

    /// <inheritdoc/>
    public override string EnglishName => "Tag";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Tag, mode);
        switch (Choose(ask))
        {
            case AtPoint:
                doc.Objects.UnselectAll();
                PlaceOneByOne(ask);
                return Result.Success;
            case null:
                return Result.Cancel;
            default:
                JsonObject[] tags = Beside(ask);
                doc.Objects.UnselectAll();
                if (tags.Length > 0 && ask.Make(tags))
                {
                    SayWhatIsEmpty(ask.Model, [.. tags.Select(t => t["id"]!.GetValue<string>()).Select(Guid.Parse)]);
                }
                return Result.Success;
        }
    });

    /// <summary>
    /// Let the user select objects, and show the tags of those that are selected now. What was selected before counts too.
    /// </summary>
    /// <returns>The option that was chosen, an empty text when the user is done, or null when the user stops.</returns>
    private static string? Choose(ObjectPrompt ask)
    {
        RhinoDoc doc = ask.Model.Doc;
        void Show()
        {
            ask.Preview.Show(Beside(ask));
            doc.Views.Redraw();
        }
        void Selected(object? sender, RhinoObjectSelectionEventArgs e) => Show();
        void Changed(SettingField field, JsonNode? value) => Show();
        RhinoDoc.SelectObjects += Selected;
        RhinoDoc.DeselectObjects += Selected;
        if (ask.Form is { } form)
        {
            form.Settings.Changed += Changed;
        }
        try
        {
            while (true)
            {
                Show();
                using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
                get.SetCommandPrompt("Select objects to tag. Press Enter when done");
                get.SetCustomGeometryFilter((item, _, _) => Can(item));
                get.AcceptNothing(true);
                get.EnablePreSelect(false, true);
                get.DeselectAllBeforePostSelect = false;
                get.EnableUnselectObjectsOnExit(false);
                Dictionary<int, SettingField> options = SettingPrompt.AddOptions(get, ObjectKind.Tag, ask.Settings, doc);
                int point = get.AddOption(AtPoint);
                switch (get.GetMultiple(1, 0))
                {
                    case GetResult.Option when get.OptionIndex() == point:
                        return AtPoint;
                    case GetResult.Option:
                        SettingPrompt.Change(options[get.OptionIndex()], ask.Settings, doc, get);
                        ask.Form?.Refresh();
                        continue;
                    case GetResult.Object or GetResult.Nothing:
                        return "";
                    default:
                        return null;
                }
            }
        }
        finally
        {
            RhinoDoc.SelectObjects -= Selected;
            RhinoDoc.DeselectObjects -= Selected;
            if (ask.Form is { } open)
            {
                open.Settings.Changed -= Changed;
            }
            ask.Preview.Clear();
        }
    }

    /// <summary>A tag for each object that is selected now.</summary>
    private static JsonObject[] Beside(ObjectPrompt ask) =>
    [
        .. ask.Model.Doc.Objects.GetSelectedObjects(false, false).Where(Can)
            .Select(o => TagEdits.Add(Guid.NewGuid(), o.Id, null, LevelStore.Of(ask.Model.Doc).List, ask.Settings)),
    ];

    private static void PlaceOneByOne(ObjectPrompt ask)
    {
        RhinoDoc doc = ask.Model.Doc;
        while (ObjectPicking.One(doc, "Select an object to tag. Press Enter when done", Can) is { } element)
        {
            Guid id = Guid.NewGuid();
            JsonObject At(Rhino.Geometry.Point3d to) =>
                TagEdits.Add(id, element, ask.Model.Units.Metres(to), LevelStore.Of(doc).List, ask.Settings);
            if (ask.Ask("Place of the tag", null, false, (preview, to, _) => preview.Show(At(to))).At is not { } point)
            {
                return;
            }
            if (ask.Make(At(point)))
            {
                SayWhatIsEmpty(ask.Model, [id]);
            }
        }
    }

    private static bool Can(RhinoObject item) => ObjectRecord.Read(item) is { Kind: not (ObjectKind.Tag or ObjectKind.Guide) };

    /// <summary>A new object has no tag setting yet, and then a tag of the starting style shows nothing.</summary>
    private static void SayWhatIsEmpty(DocumentModel model, Guid[] tags)
    {
        int empty = tags.Count(id => model.Get(id)?.Tag is { } tag && Array.TrueForAll(tag.Texts, t => t.Text.Trim().Length == 0));
        if (empty > 0)
        {
            RhinoApp.WriteLine((empty == 1 ? "1 tag is empty" : $"{empty} tags are empty") + ", because the object has no value yet for what the tag shows.");
        }
    }
}
