using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Objects that moved in the same way, so that the core moves them as one: a door that moves together with
/// its wall stays in it.
/// </summary>
internal sealed class MoveGroups(DocumentModel model, Transform[] known)
{
    private sealed record Group(Transform Move, List<Guid> Ids);

    private readonly List<Group> groups = [];

    /// <summary>The objects that the command moved, which do not follow a guide again, also those of other kinds.</summary>
    private readonly HashSet<Guid> movedByCommand = [];

    /// <summary>The objects that moved.</summary>
    public IEnumerable<Guid> Moved => groups.SelectMany(g => g.Ids);

    /// <summary>The objects that the command moved, ours or not.</summary>
    public void MovedByCommand(IEnumerable<Guid> ids) => movedByCommand.UnionWith(ids);

    /// <summary>The objects that Rhino mirrored, with how it moved them.</summary>
    public IEnumerable<(Guid Id, Transform Move)> Reflected => groups
        .Where(g => g.Move.Determinant < 0).SelectMany(g => g.Ids.Select(id => (id, g.Move)));

    /// <summary>The guides that moved, which were there before, and how.</summary>
    public IEnumerable<(Guid[] Guides, Transform Move)> Guides => groups
        .Select(g => (Guides: g.Ids.Where(id => model.Get(id)?.Kind == ObjectKind.Guide).ToArray(), g.Move)).Where(g => g.Guides.Length > 0);

    /// <summary>Objects that were moved in a way that walls and doors do not allow.</summary>
    public List<Guid> Rejected { get; } = [];

    public void Add(Guid id, Transform move)
    {
        if (model.Units.SamePlace(move, Transform.Identity))
        {
            return;
        }
        Group? group = groups.FirstOrDefault(g => IsSame(g.Move, move, id));
        if (group is null)
        {
            Transform exact = known.Where(k => IsSame(k, move, id)).DefaultIfEmpty(move).First();
            groups.Add(group = new Group(exact, []));
        }
        group.Ids.Add(id);
    }

    /// <summary>The core's edits. <paramref name="added"/> are objects the core does not have yet.</summary>
    public IEnumerable<JsonObject> Edits(Dictionary<Guid, ObjectRecord> added)
    {
        ObjectRecord? Record(Guid id) => added.GetValueOrDefault(id) ?? model.Get(id)?.Record;
        bool HasWall(Group g) => g.Ids.Exists(id => Record(id)?.Kind == ObjectKind.Wall);
        List<JsonObject> edits = [];
        List<Guid[]> moves = [];
        Guid[]? free = null;
        foreach (Group group in groups.OrderByDescending(HasWall))
        {
            // A door that is scaled without its wall is scaled along itself, as its wall keeps its direction.
            Guid[] alone = group.Move.IsRigid(1e-8) != TransformRigidType.NotRigid
                ? []
                : [.. group.Ids.Where(id => Record(id)?.Host() is { } host && !group.Ids.Contains(host))];
            Guid[] together = [.. group.Ids.Except(alone)];
            foreach (Guid[] ids in alone.Select(id => new[] { id }).Prepend(together).Where(i => i.Length > 0))
            {
                if (Movement.Describe(group.Move, model.Units, Along(ids[0])) is { } steps)
                {
                    if (ids.Any(id => model.Get(id)?.Kind == ObjectKind.Guide))
                    {
                        free ??= [.. GuideMoves.Free(model).Concat(Moved).Union(movedByCommand)];
                        edits.AddRange(steps.Select(by => GuideEdits.MoveWith(ids, by, free)));
                    }
                    else
                    {
                        edits.AddRange(steps.Select(by => Core.Edits.Transform(ids, by)));
                    }
                    moves.Add(ids);
                }
                else
                {
                    Rejected.AddRange(ids);
                }
            }
        }
        edits.AddRange(MovedTwice(moves, Record).Select(tag => TagEdits.Move(tag, model.Units.Metres(model.Block(tag)!.InsertionPoint))));
        return edits;
    }

    /// <summary>
    /// The tags that the user moved, and whose object moved in another way. They went along with that too, so they have to be
    /// put where the user left them.
    /// </summary>
    private static IEnumerable<Guid> MovedTwice(List<Guid[]> moves, Func<Guid, ObjectRecord?> record)
    {
        foreach (Guid[] ids in moves)
        {
            foreach (Guid tag in ids.Where(id => record(id)?.Kind == ObjectKind.Tag))
            {
                Guid? element = record(tag)!.Host();
                Guid?[] hosts = [element, element is { } e ? record(e)?.Host() : null];
                if (moves.Exists(m => m != ids && m.Any(id => hosts.Contains(id))))
                {
                    yield return tag;
                }
            }
        }
    }

    private Vector3d Along(Guid id)
    {
        if (model.Block(id) is not { } block)
        {
            return Vector3d.XAxis;
        }
        // The block is scaled already; the direction before that is what counts.
        Tracked? before = model.Get(id);
        return before is null
            ? new Vector3d(block.InstanceXform.M00, block.InstanceXform.M10, 0)
            : new Vector3d(before.Frame.XAxis[0], before.Frame.XAxis[1], 0);
    }

    /// <summary>Whether two moves bring an object to the same place.</summary>
    private bool IsSame(Transform a, Transform b, Guid id)
    {
        Point3d p = model.Block(id)?.InsertionPoint ?? Point3d.Origin;
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                if (Math.Abs(a[row, column] - b[row, column]) > 1e-8)
                {
                    return false;
                }
            }
        }
        return (a * p).DistanceTo(b * p) < 1e-6 * model.Units.Scale;
    }
}