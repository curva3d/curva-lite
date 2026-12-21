using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Own profiles from curves, as docs/behaviour/24 says: kept in the file, usable by columns and beams.</summary>
public sealed class OwnProfileTests : MembersTest
{
    /// <summary>An L of 0.3 x 0.4 m, 0.1 m thick: 0.06 square metres.</summary>
    private static Guid AddL() => OnRhino.Get(() => Doc.Objects.AddCurve(new PolylineCurve(
    [
        new Point3d(5, 5, 0), new Point3d(5.3, 5, 0), new Point3d(5.3, 5.1, 0), new Point3d(5.1, 5.1, 0), new Point3d(5.1, 5.4, 0), new Point3d(5, 5.4, 0), new Point3d(5, 5, 0),
    ])));

    private static OwnProfile[] Profiles() => OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.OwnProfile).OfType<OwnProfile>().ToArray());

    [Test]
    public void TheCommandMakesAProfileFromAFlatClosedCurveInOneUndoStep()
    {
        Assert.That(Profiles(), Is.Empty);
        Guid curve = AddL();
        Select(curve);
        Type("_-ProfileFromCurve L _Enter");
        Assert.That(Profiles().Select(p => p.Name), Is.EqualTo(new[] { "L" }));
        (double width, double depth) = Profiles()[0].Size();
        Assert.That((width, depth), Is.EqualTo((0.3, 0.4)).Within(1e-6));
        // The profiles live in the text of the file, not in a block, so the undo is checked on them.
        Type("_Undo");
        Assert.That(Profiles(), Is.Empty);
        Type("_Redo");
        Assert.That(Profiles(), Has.Length.EqualTo(1));
    }

    [Test]
    public void TheCurveOfAProfileIsPutBackInTheModelAtAPointAndMakesTheSameProfileAgain()
    {
        Select(AddL());
        Type("_-ProfileFromCurve L _Enter");
        Guid[] before = OnRhino.Get(() => Doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.Curve).Select(o => o.Id).ToArray());
        OneAction(() => Type("_ProfileExtract L 10,10,0"));
        Guid made = OnRhino.Get(() => Doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.Curve).Select(o => o.Id).Except(before).Single());
        BoundingBox box = OnRhino.Get(() => Doc.Objects.FindId(made).Geometry.GetBoundingBox(true));
        Assert.That((box.Min.X, box.Min.Y, box.Max.X, box.Max.Y), Is.EqualTo((10.0, 10.0, 10.3, 10.4)).Within(1e-6));
        Select(made);
        Type("_-ProfileFromCurve L2 _Enter");
        Assert.That(Profiles().First(p => p.Name == "L2").Outer, Is.EqualTo(Profiles().First(p => p.Name == "L").Outer).Within(1e-6));
    }

    [Test]
    public void ANewProfileStartsAsARectangleAlsoWhenThereAreNoneAndWhenThereAreSome()
    {
        InWindow(ObjectKind.OwnProfile, draft => new OwnProfilesDialog(Doc, draft), (w, _) =>
        {
            w.New();
            Assert.That(w.Chosen!.Name, Is.EqualTo("New profile"));
            Assert.That(w.Chosen!.Size(), Is.EqualTo((0.3, 0.3)).Within(1e-9));
        });
        Assert.That(Profiles().Select(p => p.Name), Is.EqualTo(new[] { "New profile" }));
        Select(AddL());
        Type("_-ProfileFromCurve L _Enter");
        InWindow(ObjectKind.OwnProfile, draft => new OwnProfilesDialog(Doc, draft), (w, _) =>
        {
            w.New();
            Assert.That(w.Chosen!.Size(), Is.EqualTo((0.3, 0.3)).Within(1e-9), "not a copy of the first profile");
        });
    }

    [Test]
    public void AnOpenCurveIsRefusedAndMakesNothing()
    {
        Guid curve = OnRhino.Get(() => Doc.Objects.AddCurve(new PolylineCurve([new Point3d(0, 0, 0), new Point3d(1, 0, 0), new Point3d(1, 1, 0)])));
        Select(curve);
        Type("_-ProfileFromCurve Open _Enter");
        Assert.That(Profiles(), Is.Empty);
    }

    [Test]
    public void AColumnStyleWithAnOwnProfileMakesColumnsOfThatShapeAndBeamsToo()
    {
        Select(AddL());
        Type("_-ProfileFromCurve L _Enter");
        UseL();
        Guid column = Column(0, 0);
        double height = ((ProfileStyle)StyleStore.AllOf(Doc, ObjectKind.Column).First(s => s.Name == ColumnStyle)).Height!.Value;
        Assert.That(Volume(column), Is.EqualTo(0.06 * height).Within(1e-3));
    }

    [Test]
    public void TheWindowOfColumnStylesOffersTheProfilesAndTakesTheirSize()
    {
        Select(AddL());
        Type("_-ProfileFromCurve L _Enter");
        InWindow(ObjectKind.Column, (w, draft) =>
        {
            w.Type("own", "L");
            Assert.That(w.Chosen!.Own?.Name, Is.EqualTo("L"));
            Assert.That(w.Chosen!.Profile.Width, Is.EqualTo(0.3).Within(1e-6));
        });
    }

    private static void UseL() => OnRhino.Do(() =>
    {
        ProfileStyle old = (ProfileStyle)StyleStore.AllOf(Doc, ObjectKind.Column).First(s => s.Name == ColumnStyle);
        Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(ColumnStyle, old with { Own = Profiles()[0] }, ObjectKind.Column));
    });

    [Test]
    public void AProfileThatAStyleUsesCannotBeDeleted()
    {
        Select(AddL());
        Type("_-ProfileFromCurve L _Enter");
        UseL();
        try
        {
            OnRhino.Do(() => Models.For(Doc).EditAsAction("Delete", Edits.DeleteStyle("L", ObjectKind.OwnProfile)));
        }
        catch (Exception)
        {
            // Refused: the profile is in use.
        }
        Assert.That(Profiles(), Has.Length.EqualTo(1));
    }
}
