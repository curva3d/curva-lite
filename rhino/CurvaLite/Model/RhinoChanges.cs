using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Finds out what Rhino's own commands did to our objects, by comparing the blocks with what Curva Lite wrote last, and
/// tells the core. It does not matter which command it was.
/// </summary>
internal sealed class RhinoChanges(DocumentModel model)
{
    /// <summary>A block that appeared: a copy, a paste or an import.</summary>
    /// <param name="Block">The block.</param>
    /// <param name="Record">Its record, with ids of its own.</param>
    /// <param name="Saved">The record as it was on the block.</param>
    /// <param name="Factor">How much larger another unit made it than its record says.</param>
    /// <param name="Move">How it moved from its original.</param>
    private sealed record Added(InstanceObject Block, ObjectRecord Record, ObjectRecord Saved, double Factor, Transform Move, Frame? From = null);

    /// <summary>
    /// Commands that deform objects. Rhino cannot deform a block, so it moves and turns it a little instead,
    /// which is not what the user asked for.
    /// </summary>
    private static readonly HashSet<string> Deforming =
        ["Bend", "Twist", "Taper", "Flow", "FlowAlongSrf", "Sporph", "Splop", "Maelstrom", "Stretch", "CageEdit"];

    private readonly HashSet<Guid> touched = [];
    private readonly HashSet<Guid> foreign = [];
    private readonly List<Transform> moves = [];
    private readonly HashSet<Guid> movedIds = [];

    private readonly HashSet<Guid> cutters = [];

    /// <summary>An object that cuts others from where it stands changed or went.</summary>
    public void TouchCutter(Guid id) => cutters.Add(id);

    public bool Any => touched.Count > 0 || cutters.Count > 0 || model.AllStyles.Any(s => s.IsTouched) || model.Tables.IsTouched || model.Fields.IsTouched;

    private RhinoDoc Doc => model.Doc;

    private Units Units => model.Units;

    public void Touch(Guid id) => touched.Add(id);

    /// <summary>A block that was changed where Curva Lite was not installed, perhaps in another unit.</summary>
    public void TouchForeign(Guid id)
    {
        touched.Add(id);
        foreign.Add(id);
    }

    /// <summary>Rhino says exactly how it moves objects. That has no rounding, unlike comparing.</summary>
    public void Moving(Transform move, IEnumerable<Guid> ids)
    {
        moves.Add(move);
        movedIds.UnionWith(ids);
    }

    public void Clear()
    {
        cutters.Clear();
        touched.Clear();
        foreign.Clear();
        moves.Clear();
        movedIds.Clear();
    }

    /// <summary>
    /// After undo or redo, Rhino has put back every block with its record, and the styles. Only the core is behind.
    /// </summary>
    public void Restored()
    {
        Guid[] ids = [.. touched];
        Clear();
        ObjectRecord[] records = [.. ids.Select(id => ObjectRecord.Read(model.Block(id))).OfType<ObjectRecord>()];
        Guid[] removed = [.. ids.Except(records.Select(r => r.Id)).Where(id => model.Get(id) is not null)];
        // A record can be from before the file got another unit.
        IEnumerable<(Guid, double)> factors = records.Select(r =>
            (r.Id, (ObjectRecord.ReadUnit(model.Block(r.Id)) ?? Units.Scale) / Units.Scale));
        JsonObject restore = Edits.Restore(records, removed, model.ReadStyles());
        model.Track(model.Core.Apply([restore, .. Edits.ChangeUnit(factors)]));
        foreach (Tracked known in records.Select(r => model.Get(r.Id)).OfType<Tracked>())
        {
            model.Track(known);
        }
    }

    /// <summary>Tell the core what happened and write the result.</summary>
    /// <param name="command">The command that did it, or null.</param>
    public void Apply(string? command)
    {
        bool deformed = command is not null && Deforming.Contains(command);
        Guid[] ids = [.. touched.Except(RemovedStyles.MakePlain(model, touched))];
        Transform[] known = [.. moves];
        HashSet<Guid> fromElsewhere = [.. foreign];
        Guid[] cutting = [.. cutters.Concat(touched)];
        HashSet<Guid> movedByCommand = [.. movedIds, .. ids];
        Clear();
        Array.ForEach(model.AllStyles, s => s.PutBack());
        model.Tables.PutBack();
        model.Fields.PutBack();
        Guid[] gone = [.. ids.Where(id => model.Get(id) is not null && ObjectRecord.Read(model.Block(id)) is null)];
        List<Guid> old = [.. ids.Select(id => model.Get(id)?.Definition).OfType<Guid>()];
        List<Added> added = FindAdded(ids);
        old.AddRange(added.Select(a => a.Block.InstanceDefinition.Id));
        MoveGroups groups = new(model, known);
        groups.MovedByCommand(movedByCommand);
        if (deformed)
        {
            RhinoApp.WriteLine($"{command} does not work on {ObjectRecord.Everything}.");
        }
        foreach (Guid id in deformed ? [] : ids.Except(gone))
        {
            if (model.Get(id) is { } before && model.Block(id) is { } block)
            {
                groups.Add(id, Move(block, Units.Place(before.Frame), fromElsewhere.Contains(id)));
            }
        }
        added.ForEach(a => groups.Add(a.Block.Id, a.Move));
        List<JsonObject> edits = [];
        if (added.Count > 0)
        {
            edits.AddRange(Restore(added.Select(a => (a.Record, a.Factor)), FieldCarry.Source(added.Select(a => a.Block))));
            edits.Add(Edits.DrawLast(added.Select(a => (a.Saved.Id, a.Block.Id))));
            edits.Add(Edits.RenumberSections(added.Where(a => a.Record.Kind is ObjectKind.Section or ObjectKind.Guide).Select(a => a.Block.Id)));
        }
        edits.AddRange(groups.Edits(added.ToDictionary(a => a.Block.Id, a => a.Record)));
        Guid[] elsewhere = [.. groups.Moved.Where(id => FillsRoom(added.Find(a => a.Block.Id == id)?.Record ?? model.Get(id)?.Record))];
        if (elsewhere.Length > 0)
        {
            edits.Add(SpaceEdits.Update(elsewhere, SpatialElements.Around(Doc)));
        }
        edits.AddRange(added.Where(a => StandsAlone(a, added, gone))
            .Select(a => Edits.MoveDoor(a.Block.Id, [.. a.Record.Point().Select(v => v * a.Factor)])));
        if (gone.Length > 0)
        {
            // Exploding takes a wall or door away too: what it leaves are ordinary solids.
            edits.Add(Edits.Delete(gone));
            // Cut and Block take the line out of the model too, but a drawing that was made from it stays.
            if (command is null || !new[] { "Explode", "Cut", "Block" }.Contains(command.TrimStart('-'), StringComparer.OrdinalIgnoreCase))
            {
                Drawings.SectionDeleting.DeleteDrawingsOf(Doc, [.. gone.Where(id => model.Get(id) is { Kind: ObjectKind.Section })]);
            }
        }
        Guid[] rejected = [.. groups.Rejected];
        Guid[] unwanted = [.. rejected.Where(id => model.Get(id) is null)];
        if (rejected.Length > 0)
        {
            RhinoApp.WriteLine($"W{ObjectRecord.Everything[1..]} stay upright, so they cannot be tilted or turned over.");
        }
        // The core still has the guides where they were, so it knows what lay on them.
        (Guid[] Ids, Transform Move)[] plain = [.. PlainOnGuides(groups, movedByCommand)];
        (Guid Id, Transform Move, Frame Old)[] reflected = [.. groups.Reflected
            .Select(r => (r.Id, r.Move, Old: added.Find(a => a.Block.Id == r.Id)?.From ?? model.Get(r.Id)?.Frame))
            .Where(r => r.Old is not null).Select(r => (r.Id, r.Move, r.Old!))];
        Send(edits, unwanted, gone, ids.Except(gone).Except(unwanted), [.. fromElsewhere], old);
        if (reflected.Length > 0 && MirroredSolids.Edits(model, reflected) is { Length: > 0 } turned)
        {
            model.Edit(turned);
        }
        GuideMoves.Move(model, plain.Where(p => p.Move.IsValid));
        FollowCutters(cutting);
    }

    /// <summary>Make the cuts of objects follow the objects that cut them. What they cut changes the objects that they are cut from, which may cut others.</summary>
    private void FollowCutters(IEnumerable<Guid> changed)
    {
        IEnumerable<Guid> now = changed;
        for (int round = 0; round < 3; round++)
        {
            System.Text.Json.Nodes.JsonObject[] edits = CutterIndex.Refresh(model, now);
            if (edits.Length == 0)
            {
                return;
            }
            model.Edit(edits);
            now = CutterIndex.Owners(model, edits.Select(e => Guid.Parse(e["cutter"]!.GetValue<string>())));
        }
    }

    /// <summary>The plain Rhino objects that lie on the guides that moved, and how they move with them.</summary>
    private IEnumerable<(Guid[] Ids, Transform Move)> PlainOnGuides(MoveGroups groups, HashSet<Guid> moved)
    {
        PlainObject[]? candidates = null;
        HashSet<Guid> taken = [];
        foreach ((Guid[] guides, Transform move) in groups.Guides)
        {
            candidates ??= GuideMoves.Candidates(model, moved);
            // An object on guides that moved in two ways moves with the first.
            Guid[] on = [.. model.Core.PlainOnGuides(guides, candidates, taken).Where(taken.Add)];
            if (on.Length > 0)
            {
                yield return (on, move);
            }
        }
    }

    private void Send(
        List<JsonObject> edits, Guid[] unwanted, Guid[] gone, IEnumerable<Guid> kept, Guid[] remake, List<Guid> old)
    {
        if (unwanted.Length > 0)
        {
            edits.Add(Edits.Delete(unwanted));
        }
        try
        {
            if (edits.Count > 0)
            {
                model.Edit([.. edits]);
            }
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            unwanted = [.. kept.Concat(unwanted).Where(id => model.Get(id) is null)];
            if (gone.Length > 0)
            {
                model.Edit(Edits.Delete(gone));
            }
        }
        Guid[] changedLayer = [.. kept.Where(id => model.Get(id) is { } k && model.Block(id)?.Attributes.LayerIndex != k.Layer)];
        if (remake.Length + changedLayer.Length > 0)
        {
            model.Write(model.Core.Shapes(remake.Union(changedLayer)));
        }
        model.Writing(() =>
        {
            BlockWriter writer = new(model);
            foreach (Guid id in unwanted)
            {
                Doc.Objects.Delete(id, true);
            }
            foreach (Tracked known in kept.Select(model.Get).OfType<Tracked>())
            {
                writer.PutBack(known);
            }
            old.ForEach(writer.Forget);
            writer.DeleteUnused();
        });
    }

    /// <summary>Whether it is a space that fills the room around its point, so another one after a move.</summary>
    private static bool FillsRoom(ObjectRecord? record) => record is { Kind: ObjectKind.Space } && record.FillsRoom();

    private Transform Move(InstanceObject block, Transform before, bool unitMayDiffer)
    {
        Transform now = unitMayDiffer ? Units.WithoutUnitChange(block.InstanceXform, ObjectRecord.ReadUnit(block)) : block.InstanceXform;
        return Units.SamePlace(now, before) || !before.TryGetInverse(out Transform back) ? Transform.Identity : now * back;
    }

    /// <summary>The new blocks, with records of their own and how they moved from their original.</summary>
    private List<Added> FindAdded(Guid[] ids)
    {
        (InstanceObject Block, ObjectRecord Saved)[] found = [.. ids.Where(id => model.Get(id) is null)
            .Select(model.Block).OfType<InstanceObject>()
            .Select(b => (Block: b, Saved: ObjectRecord.Read(b)))
            .Where(f => f.Saved is not null).Select(f => (f.Block, f.Saved!))
            // Rhino's numbers go up, so this is the order in which several copies of one wall were made.
            .OrderBy(f => f.Block.RuntimeSerialNumber)];
        ILookup<Guid, Guid> copies = found.ToLookup(f => f.Saved.Id, f => f.Block.Id);
        Guid? Only(Guid? host) => host is { } h && copies[h].Count() == 1 ? copies[h].First() : null;
        ObjectRecord[] records = [.. found.Select(f => f.Saved.WithIds(f.Block.Id, Only(f.Saved.Host() ?? f.Saved.SlabHost())))];
        bool[] copied = [.. found.Select(f => IsCopy(f.Block, f.Saved))];
        double[] factors = [.. found.Select((f, i) => Factor(f.Block, copied[i]))];
        Dictionary<Guid, Frame> frames = Frames([.. records.Zip(factors)]);
        List<Added> added = [];
        for (int i = 0; i < found.Length; i++)
        {
            (InstanceObject block, ObjectRecord saved) = found[i];
            Frame? before = copied[i] ? model.Get(saved.Id)!.Frame : frames.GetValueOrDefault(block.Id);
            Transform move = before is null ? Transform.Identity : Move(block, Units.Place(before), !copied[i]);
            added.Add(new Added(block, records[i], saved, factors[i], move, before));
        }
        return [.. added.Select(a => a with { Record = WithCopiedHost(a, added) })];
    }

    /// <summary>
    /// Whether a block is a copy of one in this model. A block from another file can have the same record,
    /// but not the same definition when its unit differs.
    /// </summary>
    private bool IsCopy(InstanceObject block, ObjectRecord saved) =>
        model.Get(saved.Id) is { } original && original.Saved == saved.Text && original.Definition == block.InstanceDefinition.Id;

    private double Factor(InstanceObject block, bool isCopy)
    {
        double? unit = ObjectRecord.ReadUnit(block);
        return isCopy ? (unit ?? Units.Scale) / Units.Scale : Units.FromUnit(block.InstanceXform, unit).Factor;
    }

    /// <summary>
    /// Several copies at once, as an array makes: a door belongs to the wall that moved as it did, and a tag to the object
    /// that did.
    /// </summary>
    private ObjectRecord WithCopiedHost(Added door, List<Added> all)
    {
        Guid? host = door.Saved.Host() ?? door.Saved.SlabHost();
        if (host is null || all.Count(a => a.Saved.Id == host) < 2)
        {
            return door.Record;
        }
        Added? copy = all.FirstOrDefault(a => a.Saved.Id == host && Units.SamePlace(a.Move, door.Move));
        return copy is null ? door.Record : door.Record.WithIds(door.Block.Id, copy.Block.Id);
    }

    /// <summary>Where the core would put these records, without adding them.</summary>
    private Dictionary<Guid, Frame> Frames((ObjectRecord, double)[] records) => records.Length == 0
        ? []
        : model.Core.Preview(Restore(records)).Objects.ToDictionary(o => o.Id, o => o.Frame);

    private static IEnumerable<JsonObject> Restore(IEnumerable<(ObjectRecord Record, double Factor)> saved, JsonObject? source = null) =>
        Edits.ChangeUnit(saved.Select(s => (s.Record.Id, s.Factor)))
            .Prepend(PastedFields(Edits.Restore([.. saved.Select(s => s.Record)], [], null), source));

    /// <summary>
    /// Say that the values of these objects come from another place: the core brings them in, and drops those whose
    /// field in this file holds another kind of value, with a message.
    /// </summary>
    private static JsonObject PastedFields(JsonObject restore, JsonObject? source)
    {
        restore["source_fields"] = source ?? new JsonObject();
        return restore;
    }

    /// <summary>
    /// A door that came without its wall and was not moved. It goes into the wall that is here, if any.
    /// A door that was moved looks for a wall already.
    /// </summary>
    private bool StandsAlone(Added a, List<Added> all, Guid[] gone) =>
        a.Record.Kind is ObjectKind.Door or ObjectKind.Opening or ObjectKind.Window && a.Move == Transform.Identity && a.Record.Host() is { } host
        && all.TrueForAll(other => other.Block.Id != host) && (model.Get(host) is null || gone.Contains(host));
}