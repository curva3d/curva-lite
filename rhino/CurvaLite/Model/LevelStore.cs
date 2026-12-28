using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The buildings and levels of the open documents. They are saved as a text of the document, written with the first
/// change, so undo covers them and a file without that text stays as it is. The text says which unit the file had, as
/// the records of walls do: when the unit changes and the model is not scaled, the numbers stay.
/// </summary>
internal static class LevelStore
{
    /// <summary>What was read from a text: the levels, or why they cannot be used.</summary>
    private sealed record Known(string? Text, double Unit, double Written, FileLevels? Levels, string? Error);

    private static readonly Dictionary<uint, Known> Read = [];
    private static readonly Dictionary<uint, Known> Seen = [];
    private static readonly Dictionary<uint, string?> Importing = [];

    /// <summary>The unit for lists that do not say theirs: the one that a document had when it was opened.</summary>
    private static readonly Dictionary<uint, double> Written = [];

    /// <summary>The levels of a document.</summary>
    /// <exception cref="CoreException">A newer version of Curva Lite made them.</exception>
    public static FileLevels Of(RhinoDoc doc)
    {
        Known known = Look(doc);
        return known.Levels ?? throw new CoreException(known.Error ?? "");
    }

    /// <summary>The same, or null when they cannot be used.</summary>
    public static FileLevels? Find(RhinoDoc doc) => Look(doc).Levels;

    /// <summary>Change the list, and what moves along with it, as one undo step.</summary>
    /// <exception cref="CoreException">The change is not possible. Nothing has changed.</exception>
    public static void Edit(RhinoDoc doc, JsonObject edit) => Edit(doc, [edit]);

    /// <summary>Several changes one after the other, as one undo step. When one is not possible, nothing changes.</summary>
    /// <exception cref="CoreException">A change is not possible. Nothing has changed.</exception>
    public static void Edit(RhinoDoc doc, IEnumerable<JsonObject> edits)
    {
        FileLevels before = Of(doc);
        double unit = Units.Of(doc).Scale;
        FileLevels after = before;
        foreach (JsonObject edit in edits)
        {
            after = CoreSession.Levels(Edits.Json(after.List), edit, unit, unit);
        }
        string text = Text(after);
        if (text == Text(before))
        {
            return;
        }
        uint record = doc.BeginUndoRecord("Levels");
        try
        {
            if (!before.Places.SequenceEqual(after.Places))
            {
                // This can be refused, so it comes first.
                Models.Find(doc)?.Edit(Edits.FollowLevels(before.List, after.List));
            }
            In(doc).Write(text);
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
        doc.Modified = true;
        Update(doc);
    }

    /// <summary>
    /// Before the document is saved, write down the list when the unit that it was made in is only known here, so when
    /// the walls in the file do not tell it either.
    /// </summary>
    public static void Saving(RhinoDoc doc)
    {
        Known known = Look(doc);
        double found = known.Text is null ? UnitOfWalls(doc) : known.Unit;
        if (known.Levels is not null && UnitOf(Json(known.Text)) is null && !new Units(found).Same(known.Written))
        {
            In(doc).WriteUnrecorded(Text(known.Levels));
        }
    }

    /// <summary>Let the views follow when the list changed, also by undo, and say what another unit did to it.</summary>
    public static void Update(RhinoDoc? doc)
    {
        if (doc is null)
        {
            return;
        }
        Known now = Look(doc);
        Known? before = Seen.GetValueOrDefault(doc.RuntimeSerialNumber);
        if (before is not null && before.Unit != now.Unit && now.Text is null && doc.Objects.Count == 0)
        {
            // Nothing is in the file yet, so there are no numbers to keep: it starts like any new file.
            Written[doc.RuntimeSerialNumber] = now.Unit;
            now = Look(doc);
        }
        Seen[doc.RuntimeSerialNumber] = now;
        if (before is not null && now != before)
        {
            if (now.Unit != before.Unit && now.Levels?.Note is { } note)
            {
                RhinoApp.WriteLine(note);
            }
            if (before.Levels is not null && now.Levels is not null)
            {
                LevelViews.Follow(doc, (before.Levels, before.Unit), (now.Levels, now.Unit));
            }
            doc.Views.Redraw();
        }
    }

    /// <summary>
    /// Rhino scales the model to the unit it has now, so the real sizes stay. In a command this belongs to its undo step,
    /// which takes back the unit as well. Otherwise Rhino forgets the steps before it, and those of the list must go too.
    /// </summary>
    public static void Scaled(RhinoDoc doc, double factor)
    {
        if (Look(doc) is { Text: null } && doc.Objects.Count == 0)
        {
            Written[doc.RuntimeSerialNumber] *= factor;
        }
        else if (Rescaled(doc, factor) is not { } text)
        {
            return;
        }
        else if (doc.CurrentUndoRecordSerialNumber != 0)
        {
            In(doc).Write(text);
        }
        else
        {
            In(doc).WriteUnrecorded(text);
            doc.ClearUndoRecords(false);
        }
    }

    /// <summary>
    /// Read the list of a document that was opened. When its unit was changed without Curva Lite, the walls show whether
    /// the model was scaled.
    /// </summary>
    public static void Opened(RhinoDoc doc)
    {
        Forget(doc);
        if (Models.Refusal(doc) is not null)
        {
            return;
        }
        Units units = Units.Of(doc);
        string? text = In(doc).Value;
        if (text is null)
        {
            Written[doc.RuntimeSerialNumber] = UnitOfWalls(doc);
        }
        else if (UnitOf(Json(text)) is { } unit && !units.Same(unit) && UnitsOfWalls(doc, units.Scale / unit).Any(new Units(unit).Same))
        {
            double size = units.Scale / unit;
            // Opening a file does not change it. The next time this is found again.
            bool isModified = doc.Modified;
            In(doc).WriteUnrecorded(Rescaled(doc, size));
            doc.Modified = isModified;
        }
    }

    public static void Forget(RhinoDoc doc)
    {
        Written.Remove(doc.RuntimeSerialNumber);
        Read.Remove(doc.RuntimeSerialNumber);
        Seen.Remove(doc.RuntimeSerialNumber);
    }

    /// <summary>
    /// Remember the list before an import. Rhino takes over the texts of the other file where this one has none, but
    /// its levels are not of this file.
    /// </summary>
    public static void BeforeImport(RhinoDoc doc) => Importing[doc.RuntimeSerialNumber] = In(doc).Value;

    public static void AfterImport(RhinoDoc doc)
    {
        if (Importing.Remove(doc.RuntimeSerialNumber, out string? text))
        {
            In(doc).PutBack(text);
        }
    }

    private static DocumentText In(RhinoDoc doc) => new(doc, "Levels");

    private static string Text(FileLevels levels) => JsonSerializer.Serialize(levels.List, CoreSession.Names);

    /// <summary>The text of a list whose numbers became so many times larger, or null when there are no levels.</summary>
    private static string? Rescaled(RhinoDoc doc, double factor)
    {
        if (Look(doc) is not { Levels: { } levels, Unit: var unit })
        {
            return null;
        }
        LevelList list = levels.List with { Unit = unit * factor };
        return Text(CoreSession.Levels(Edits.Json(list), null, unit, unit));
    }

    /// <summary>
    /// The unit that walls, doors, openings and slabs were made in when the file got another one and they kept their numbers.
    /// A file without a list had the starting list then too.
    /// </summary>
    private static double UnitOfWalls(RhinoDoc doc)
    {
        Units now = Units.Of(doc);
        return UnitsOfWalls(doc, 1).Where(u => !now.Same(u)).GroupBy(u => u).OrderByDescending(g => g.Count())
            .Select(g => g.Key).FirstOrDefault(now.Scale);
    }

    /// <summary>The units in the records of the blocks that Rhino scaled so many times.</summary>
    private static IEnumerable<double> UnitsOfWalls(RhinoDoc doc, double size) => Models.Find(doc) is not { } model ? []
        : model.Objects.Keys.Select(model.Block).OfType<Rhino.DocObjects.InstanceObject>()
            .Where(b => Math.Abs((Units.SizeOf(b.InstanceXform) / size) - 1) < 1e-6)
            .Select(b => ObjectRecord.ReadUnit(b)).OfType<double>();

    private static double? UnitOf(JsonNode? list) =>
        list is JsonObject o && o["unit"] is JsonValue value && value.TryGetValue(out double unit) && unit > 0 ? unit : null;

    /// <summary>Views ask for this each time they are drawn, so a text is only read once.</summary>
    private static Known Look(RhinoDoc doc)
    {
        string? text = In(doc).Value;
        double unit = Units.Of(doc).Scale;
        if (Models.Refusal(doc) is { } why)
        {
            return new Known(text, unit, unit, null, why);
        }
        Written.TryAdd(doc.RuntimeSerialNumber, unit);
        double written = Written[doc.RuntimeSerialNumber];
        if (!Read.TryGetValue(doc.RuntimeSerialNumber, out Known? known)
            || (known.Text, known.Unit, known.Written) != (text, unit, written))
        {
            Read[doc.RuntimeSerialNumber] = known = Parse(text, unit, written);
        }
        return known;
    }

    private static Known Parse(string? text, double unit, double written)
    {
        try
        {
            return new Known(text, unit, written, CoreSession.Levels(Json(text), null, unit, written), null);
        }
        catch (CoreException e)
        {
            return new Known(text, unit, written, null, e.Message);
        }
    }

    /// <summary>The text as data. Damaged text is like none: the core then gives the list of a new file.</summary>
    private static JsonNode? Json(string? text)
    {
        try
        {
            return text is null ? null : JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
