using CurvaLite.Core;
using CurvaLite.Drawings;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The kind of joint of the walls at a corner (docs/behaviour/26-curved-walls.md), set with the edits of the command WallJoint.</summary>
public sealed class WallJointTests : DrawingsTest
{
    private Guid[] Corner()
    {
        Guid[] before = Ids(ObjectKind.Wall);
        Type("_-Wall _Style Generic_300_mm 0,0 4,0 _Enter _Enter");
        Type("_-Wall _Style Generic_300_mm 0,0 0,3 _Enter _Enter");
        AssertRight();
        return [.. Ids(ObjectKind.Wall).Except(before)];
    }

    private void Choose(Guid[] walls, string kind, int order) => OnRhino.Do(() =>
    {
        DocumentModel model = Models.Find(Doc)!;
        model.Edit(JointEdits.Choose(model, walls, kind, order));
    });

    private bool FilledOutside() => IsFilled(Plan(-1, -1, 5, 4, 20, 0), 0.9, 0.9);

    [Test]
    public void TheChoiceOfTheCornerChangesHowTheWallsMeetAndGoesBackWithAutomatic()
    {
        Guid[] walls = Corner();
        Assert.That(FilledOutside(), "automatic: a mitre fills the outside of the corner");
        Choose(walls, "none", 1);
        Assert.That(FilledOutside(), Is.False, "none: each wall ends at its own line");
        Choose(walls, "butt", 1);
        Assert.That(FilledOutside(), "a butt fills it, as one of the walls runs through");
        Choose(walls, "automatic", 1);
        Assert.That(FilledOutside());
    }
}
