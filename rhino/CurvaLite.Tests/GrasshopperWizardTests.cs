using CurvaLite.Core;
using CurvaLite.Gh;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The insert point, the groups and the rows of the wizard (description 42, sections 3 and 4).</summary>
public sealed class GrasshopperWizardTests : MembersTest
{
    private const string Made = "Cornered";

    [SetUp]
    public void Prepare()
    {
        GhRunner.Reset();
        GhTrust.Reset();
        GhTrust.Ask = _ => true;
        OnRhino.Do(GhLoader.Ensure);
    }

    private static T Put<T>(GH_Document document, T item, float x, float y)
        where T : IGH_DocumentObject
    {
        item.CreateAttributes();
        item.Attributes.Pivot = new System.Drawing.PointF(x, y);
        document.AddObject(item, false);
        return item;
    }

    private static Param_Number Number(GH_Document document, string name, double value, float y)
    {
        Param_Number number = Put(document, new Param_Number { NickName = name }, 0, y);
        number.PersistentData.Append(new GH_Number(value));
        return number;
    }

    /// <summary>A box about the origin, with its sizes in a group "Size", and a point one unit along X.</summary>
    private static byte[] Cornered() => OnRhino.Get(() =>
    {
        GH_Document document = new();
        Param_Number width = Number(document, "Width", 0.2, 0);
        Param_Number depth = Number(document, "Depth", 0.3, 50);
        Param_Number height = Number(document, "Height", 1.5, 100);
        Param_Point corner = Put(document, new Param_Point { NickName = "Corner" }, 0, 150);
        corner.PersistentData.Append(new GH_Point(new Point3d(1, 0, 0)));
        IGH_Component box = Put(document, (IGH_Component)Grasshopper.Instances.ComponentServer.ObjectProxies.First(p => p.Desc.Name == "Center Box" && !p.Obsolete).CreateInstance(), 300, 0);
        box.Params.Input[1].AddSource(width);
        box.Params.Input[2].AddSource(depth);
        box.Params.Input[3].AddSource(height);
        Param_Brep body = Put(document, new Param_Brep { NickName = "Body" }, 500, 0);
        body.AddSource(box.Params.Output[0]);
        GH_Group group = new() { NickName = "Size" };
        group.AddObject(width.InstanceGuid);
        group.AddObject(depth.InstanceGuid);
        Put(document, group, 0, 0);
        string file = File("cornered.gh");
        Assert.That(new GH_DocumentIO(document).SaveQuiet(file), Is.True);
        return System.IO.File.ReadAllBytes(file);
    });

    [Test]
    public void TheRowsAreFilteredByGroupAndChangedTogetherAndTheColumnStandsAtItsInsertPoint()
    {
        Cornered();
        string file = File("cornered.gh");
        GhStyle chosen = OnRhino.Get(() =>
        {
            using GhWizard wizard = new(Doc, "Column", null, []);
            wizard.Open(file);
            wizard.Next();
            wizard.SetName(Made);
            wizard.SetInsertPoint("Corner");
            wizard.Next();
            wizard.Next();
            Assert.That(wizard.Step, Is.EqualTo(4), wizard.Message);
            wizard.Filter("Size");
            Assert.That(wizard.Rows, Is.EqualTo(new[] { "Width", "Depth" }));
            wizard.Filter("");
            Assert.That(wizard.Rows, Is.EqualTo(new[] { "Height" }), "those in no group");
            wizard.Filter(null);
            wizard.Tick("Width", true);
            wizard.Tick("Depth", true);
            wizard.SetEditable("Width", "object");
            return wizard.Chosen!;
        });
        Assert.That(chosen.Points, Is.EqualTo(new[] { "Corner" }));
        Assert.That(chosen.InsertPoint, Is.EqualTo("Corner"));
        Assert.That(chosen.Inputs.Select(i => (i.Name, i.Editable, i.Group)), Is.EqualTo(new[] { ("Width", "object", "Size"), ("Depth", "object", "Size"), ("Height", "style", (string?)null) }));

        GhTrust.Grant(chosen);
        Edit(Edits.AddStyle(GhStyleDialogs.Basis(ObjectKind.Column, Made, chosen), ObjectKind.Column));
        Guid column = Column(5, 0, $"_Style=\"{Made}\"");
        BoundingBox around = OnRhino.Get(() => Doc.Objects.FindId(column).Geometry.GetBoundingBox(true));
        Assert.That(around.Center.X, Is.EqualTo(4).Within(1e-6), "the point of the file is where the column is put");
        Assert.That(around.Max.X - around.Min.X, Is.EqualTo(0.4).Within(1e-6));
    }
}
