using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Rhino.Render;

namespace CurvaLite.Tests;

/// <summary>The attributes of styles and of their parts, as docs/behaviour/31-style-attributes.md says.</summary>
public sealed class AttributeTests : GuidesTest
{
    private const string Outside = "Outside wall 350 mm", Render = "Walls::Render", Brick = "Brick";

    private static readonly ObjectKind[] Kinds =
    [
        ObjectKind.Wall, ObjectKind.Slab, ObjectKind.Column, ObjectKind.Beam, ObjectKind.Window, ObjectKind.Stair, ObjectKind.Railing,
        ObjectKind.CurtainWall, ObjectKind.Space, ObjectKind.Tag, ObjectKind.Guide,
    ];

    private static readonly ObjectKind[] WithTables = [.. Kinds, ObjectKind.Table];

    private Guid OutsideWall(double y = 0) =>
        Make($"_-Wall _Style {Outside.Replace(' ', '_')} 0,{Text(y)} 4,{Text(y)} _Enter _Enter", ObjectKind.Wall);

    private static StylesWindow WindowOf(ObjectKind kind, StyleDraft draft) => kind switch
    {
        ObjectKind.Column or ObjectKind.Beam => new ProfilesDialog(Doc, draft),
        ObjectKind.Window => new WindowsDialog(Doc, draft),
        ObjectKind.Stair => new StairsDialog(Doc, draft),
        ObjectKind.Railing => new RailingsDialog(Doc, draft),
        ObjectKind.CurtainWall => new CurtainWallsDialog(Doc, draft),
        ObjectKind.Space => new SpacesDialog(Doc, draft),
        ObjectKind.Tag => new TagsDialog(Doc, draft),
        ObjectKind.Table => new TablesDialog(Doc, draft),
        ObjectKind.Guide => new GuidesDialog(Doc, draft),
        _ => new StylesDialog(Doc, draft),
    };

    /// <summary>Type attributes of a part in the window of a style, as the user does.</summary>
    private static void Look(ObjectKind kind, string style, string part, params (string Key, string Value)[] typed) =>
        InWindow(kind, draft => WindowOf(kind, draft), (window, _) =>
        {
            window.Select(style);
            window.Looks.Choose(part);
            foreach ((string key, string value) in typed)
            {
                window.Looks.Type(key, value);
                Assert.That(window.Message, Is.Empty, $"{key} {value}");
            }
        });

    private static void Look(string part, params (string Key, string Value)[] typed) => Look(ObjectKind.Wall, Outside, part, typed);

    /// <summary>The parts of an object with their attributes.</summary>
    private static (string Name, ObjectAttributes Look, GeometryBase Shape)[] Parts(Guid id) => OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects().Select(o => (o.Attributes.Name, o.Attributes.Duplicate(), o.Geometry.Duplicate())).ToArray());

    private static ObjectAttributes Part(Guid id, string name) => Parts(id).First(p => p.Name == name).Look;

    private static string LayerOf(ObjectAttributes look) => OnRhino.Get(() => Doc.Layers[look.LayerIndex].FullPath);

    private static void AddMaterial(string name, System.Drawing.Color colour) => OnRhino.Do(() =>
        Doc.RenderMaterials.Add(RenderMaterial.CreateBasicMaterial(new Material { Name = name, DiffuseColor = colour }, Doc)));

    private static void SetLayer(string path, Action<Layer> change) => OnRhino.Do(() => change(Doc.Layers[Doc.Layers.FindByFullPath(path, -1)]));

    private static void Coloured(Guid id, System.Drawing.Color colour) => OnRhino.Do(() =>
    {
        ObjectAttributes look = Doc.Objects.FindId(id).Attributes.Duplicate();
        (look.ColorSource, look.ObjectColor) = (ObjectColorSource.ColorFromObject, colour);
        Doc.Objects.ModifyAttributes(id, look, true);
    });

    private static string Hex(System.Drawing.Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    /// <summary>An object of each kind, with the style that it has.</summary>
    private (Guid Id, string Style) One(ObjectKind kind)
    {
        Guid made = kind switch
        {
            ObjectKind.Wall => OutsideWall(),
            ObjectKind.Slab => Slab(0, 0, 4, 3),
            ObjectKind.Column => Column(1, 1),
            ObjectKind.Beam => Beam("0,0,3", "4,0,3"),
            ObjectKind.Window => WindowInWall(),
            ObjectKind.Stair => Make("_-Stair 0,0 9,0 _Enter", ObjectKind.Stair),
            ObjectKind.Railing => Make("_-Railing 0,0 3,0 _Enter _Enter", ObjectKind.Railing),
            ObjectKind.CurtainWall => Make("_-CurtainWall 0,0 4,0 _Enter", ObjectKind.CurtainWall),
            ObjectKind.Space => RoomSpace(),
            ObjectKind.Tag => Tag(OutsideWall()),
            _ => Guide(0, 0, 4, 0),
        };
        return (made, Setting(made, "style")!.GetValue<string>());
    }

    private Guid Window(double x, double y) => Make(
        $"_-Window _Style=One_leaf {WindowSize} _Elevation=0.9 {Text(x)},{Text(y)} {Text(x)},{Text(y + 1)} _Enter", ObjectKind.Window);

    private Guid WindowInWall()
    {
        Wall(-2, 0, 2, 0);
        return Window(0, 0);
    }

    private Guid RoomSpace()
    {
        Walls(0, 0, 6, 4);
        return Space(3, 2);
    }

    [Test]
    public void ALayerOfAWallHasItsOwnLayerColourAndMaterial()
    {
        AddMaterial(Brick, System.Drawing.Color.Firebrick);
        Guid[] walls = [OutsideWall(), OutsideWall(5)];
        double before = Volume(walls[0]);
        OneAction(() => Look("Layer 4", ("layer", "own"), ("layer_own", Render), ("colour", "own"), ("colour_own", "#c04020"), ("material", "own:Brick")));
        foreach (Guid wall in walls)
        {
            Assert.That(Parts(wall).Where(p => p.Shape is Brep).Select(p => p.Name), Is.EqualTo(new[] { "Layer 1", "Layer 2", "Layer 3", "Layer 4" }));
            AssertVolume(wall, before);
            ObjectAttributes render = Part(wall, "Layer 4"), blocks = Part(wall, "Layer 2");
            Assert.That((LayerOf(render), LayerOf(blocks)), Is.EqualTo((Render, "Walls")));
            Assert.That((render.ColorSource, Hex(render.ObjectColor)), Is.EqualTo((ObjectColorSource.ColorFromObject, "#c04020")));
            Assert.That((render.MaterialSource, blocks.MaterialSource), Is.EqualTo((ObjectMaterialSource.MaterialFromObject, ObjectMaterialSource.MaterialFromParent)));
            Assert.That(OnRhino.Get(() => Doc.Materials[render.MaterialIndex].DiffuseColor.ToArgb()), Is.EqualTo(System.Drawing.Color.Firebrick.ToArgb()));
            Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(wall).Attributes.LayerIndex].FullPath), Is.EqualTo("Walls"), "the wall stays");
        }
        // The render is on the left of the wall.
        Show("Top", new BoundingBox(1.9, 0.1, 0, 2.1, 0.2, 3));
        (System.Drawing.Color seen, System.Drawing.Color beside) = (Colour("Top", new Point3d(2, 0.165, 2.7), "Shaded"), Colour("Top", new Point3d(2, 0.12, 2.7), "Shaded"));
        Assert.That(seen.R - seen.B, Is.GreaterThan(60), $"the render is red: {Hex(seen)}");
        Assert.That(Math.Abs(beside.R - beside.B), Is.LessThan(30), $"the insulation is not: {Hex(beside)}");
    }

    /// <summary>
    /// Layer 1 says "by layer" itself. Layer 4 takes it from its style, so it means the layer of the wall, though it is on another.
    /// </summary>
    [Test]
    public void APartThatLooksLikeALayerFollowsThatLayer()
    {
        Guid wall = OutsideWall();
        (string, string)[] byLayer = [("colour", "by_layer"), ("print_colour", "by_layer"), ("print_width", "by_layer")];
        Look("", byLayer);
        Look("Layer 1", [("layer", "own"), ("layer_own", Render), .. byLayer]);
        Look("Layer 4", ("layer", "own"), ("layer_own", Render));
        string[] Looks() => OnRhino.Get(() => Parts(wall).Where(p => p.Shape is Brep).Select(p =>
            $"{p.Name} {Hex(p.Look.DrawColor(Doc))} {Hex(p.Look.ComputedPlotColor(Doc))} {p.Look.ComputedPlotWeight(Doc)}").ToArray());
        void Change(string layer, System.Drawing.Color colour, double width)
        {
            SetLayer(layer, l => (l.Color, l.PlotColor, l.PlotWeight) = (colour, colour, width));
            OnRhino.WaitUntilIdle();
        }
        Change(Render, System.Drawing.Color.Red, 0.5);
        Change("Walls", System.Drawing.Color.Blue, 0.7);
        string[] expected = ["Layer 1 #ff0000 #ff0000 0.5", "Layer 2 #0000ff #0000ff 0.7", "Layer 3 #0000ff #0000ff 0.7", "Layer 4 #0000ff #0000ff 0.7"];
        Assert.That(Looks(), Is.EqualTo(expected));
        AssertRight();
        Change("Walls", System.Drawing.Color.Lime, 0.7);
        Assert.That(Looks()[3], Is.EqualTo("Layer 4 #00ff00 #00ff00 0.7"), "a second time");
    }

    [Test]
    public void AFileKeepsTheLooksAndAnotherFileGetsThemAlong()
    {
        AddMaterial(Brick, System.Drawing.Color.Firebrick);
        Guid wall = OutsideWall();
        Look("Layer 4", ("layer", "own"), ("layer_own", Render), ("material", "own:Brick"), ("section_style", "own"), ("pattern", "Grid"), ("pattern_turn", "45"));
        Look("", ("print_width", "own"), ("print_width_own", "0.5"));
        string file = File("attributes.3dm"), before = State();
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        AssertLooks();
        NewModel(UnitSystem.Meters);
        Guid here = OutsideWall(9);
        OneAction(() => Type($"_-Import {file} _Enter"));
        AssertLooks();
        Assert.That(Setting(wall, "style")!.GetValue<string>(), Is.EqualTo(Outside + " 2"), "another style has that name");
        Assert.That(Parts(here).Count(p => p.Shape is Brep), Is.EqualTo(1));

        // Without any plug-in they are ordinary attributes.
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(wall).Geometry;
        ObjectAttributes render = plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(i => plain.Objects.FindId(i).Attributes).First(a => a.Name == "Layer 4");
        Assert.That(plain.AllLayers.FindIndex(render.LayerIndex).FullPath, Is.EqualTo(Render));

        void AssertLooks()
        {
            ObjectAttributes look = Part(wall, "Layer 4");
            Assert.That((LayerOf(look), look.PlotWeight, look.MaterialSource), Is.EqualTo((Render, 0.5, ObjectMaterialSource.MaterialFromObject)));
            Assert.That(OnRhino.Get(() => Doc.Materials[look.MaterialIndex].DiffuseColor.ToArgb()), Is.EqualTo(System.Drawing.Color.Firebrick.ToArgb()));
            Rhino.DocObjects.SectionStyle? own = look.GetCustomSectionStyle();
            Assert.That(own, Is.Not.Null);
            Assert.That(OnRhino.Get(() => Doc.HatchPatterns[own!.HatchIndex].Name), Is.EqualTo("Grid"));
            Assert.That(own!.HatchRotationRadians, Is.EqualTo(Math.PI / 4).Within(1e-9));
        }
    }

    [Test]
    public void TurningTheLayerOfAPartOffHidesOnlyThatPart()
    {
        Guid wall = OutsideWall();
        Look("Layer 4", ("layer", "own"), ("layer_own", Render));
        string before = Shapes();
        Show("Front", new BoundingBox(1, -1, 1, 2, 1, 2));
        Show("Top", new BoundingBox(1.9, 0.1, 0, 2.1, 0.2, 3));
        // In the 20 mm of render, and in the insulation behind it.
        Point3d render = new(2.02, 0.165, 2.7), insulation = new(2.02, 0.12, 2.7);
        Assert.That((IsSeen("Top", render), IsSeen("Top", insulation)), Is.EqualTo((true, true)));
        SetLayer(Render, l => l.IsVisible = false);
        Assert.That((IsSeen("Top", render), IsSeen("Top", insulation)), Is.EqualTo((false, true)));
        Assert.That(OnRhino.Get(() => PartLooks.Shown((InstanceObject)Doc.Objects.FindId(wall)).Select(p => p.Attributes.Name).ToArray()), Has.None.EqualTo("Layer 4"));
        SetLayer(Render, l => l.IsVisible = true);
        Assert.That(Shapes(), Is.EqualTo(before));
        Assert.That(IsSeen("Top", render), Is.True);
    }

    [Test]
    public void AHiddenPartIsNowhere()
    {
        OutsideWall();
        Look("Layer 3", ("visible", "hidden"));
        Show("Top", new BoundingBox(1.9, -0.2, 0, 2.1, 0.2, 3));
        Point3d blocks = new(2.02, -0.08, 2.7), cavity = new(2.02, 0.12, 2.7);
        Assert.That((IsSeen("Top", blocks), IsSeen("Top", cavity)), Is.EqualTo((true, false)));
        Assert.That(Parts(Ids(ObjectKind.Wall)[0]).Select(p => p.Name).Where(n => n != "Layer"), Is.EqualTo(new[] { "Layer 1", "Layer 2", "Layer 4" }));
        Look("Layer 3", ("visible", "by_parent"));
        Assert.That(IsSeen("Top", cavity), Is.True);
    }

    /// <summary>A part says "by object", and for a part "by parent" comes down to the same.</summary>
    [Test]
    public void AnObjectGivesItsOwnLooksToPartsThatAreByObject()
    {
        Guid wall = OutsideWall();
        Look("Layer 4", ("colour", "own"), ("colour_own", "#00ff00"));
        Coloured(wall, System.Drawing.Color.Red);
        ObjectAttributes[] parts = [.. Parts(wall).Where(p => p.Shape is Brep).Select(p => p.Look)];
        Assert.That(parts.Select(p => p.ColorSource), Is.EqualTo(Enumerable.Repeat(ObjectColorSource.ColorFromParent, 3).Append(ObjectColorSource.ColorFromObject)));
        Assert.That(parts.Select(p => p.SectionAttributesSource), Is.All.EqualTo(ObjectSectionAttributesSource.FromParent));
        Assert.That(OnRhino.Get(() =>
        {
            InstanceObject item = (InstanceObject)Doc.Objects.FindId(wall);
            return item.InstanceDefinition.GetObjects().Where(o => o.Geometry is Brep).Select(o => Hex(PartLooks.Colour(o.Attributes, item, View("Top").ActiveViewport))).ToArray();
        }), Is.EqualTo(new[] { "#ff0000", "#ff0000", "#ff0000", "#00ff00" }));
    }

    [Test]
    public void AWallOnAnotherLayerKeepsThePartsThatHaveOneOfTheirOwn()
    {
        Guid wall = OutsideWall();
        Look("Layer 4", ("layer", "own"), ("layer_own", Render));
        int other = OnRhino.Get(() => Doc.Layers.Add("Other", System.Drawing.Color.Blue));
        OneAction(() => OnRhino.Do(() =>
        {
            uint record = Doc.BeginUndoRecord("Layer");
            ObjectAttributes look = Doc.Objects.FindId(wall).Attributes.Duplicate();
            look.LayerIndex = other;
            Doc.Objects.ModifyAttributes(wall, look, true);
            Doc.EndUndoRecord(record);
        }));
        Assert.That((LayerOf(Part(wall, "Layer 1")), LayerOf(Part(wall, "Layer 4"))), Is.EqualTo(("Other", Render)));
        Look("", ("layer", "own"), ("layer_own", "All parts"));
        Assert.That(Parts(wall).Where(p => p.Shape is Brep).Select(p => LayerOf(p.Look)), Is.EqualTo(new[] { "All parts", "All parts", "All parts", Render }));
        Assert.That(Known(wall).Layer, Is.EqualTo(other), "the layer of the wall is still known");
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,1"));
    }

    /// <summary>The cut of a wall in a floor plan and a live section is one face, whatever its layers look like.</summary>
    [Test]
    public void AWallWithLooksIsCutAsOneFace()
    {
        Guid wall = OutsideWall();
        Window(2, 0);
        Limit[] limits = [new(new Point3d(0, 0, 1.4), -Vector3d.ZAxis, false), new(new Point3d(0.5, 0, 0), Vector3d.XAxis, false), new(new Point3d(2, 0, 0), Vector3d.XAxis, false)];
        (int, double, int)[] Cuts() => OnRhino.Get(() => limits.Select(l =>
        {
            CutFace face = CutFaces.Of([Doc.Objects.FindId(wall)], l).Single().Face;
            return (face.Outlines.Length, Math.Round(face.Fills.Sum(f => AreaMassProperties.Compute(f).Area), 6), face.Layers.Length);
        }).ToArray());
        (int, double, int)[] before = Cuts();
        Look("Layer 4", ("colour", "own"));
        Assert.That(Parts(wall).Count(p => p.Name.StartsWith("Layer ", StringComparison.Ordinal)), Is.GreaterThanOrEqualTo(4));
        Assert.That(Cuts(), Is.EqualTo(before));
    }

    [Test]
    public void ADrawingShowsAWallWithLooksAsBefore()
    {
        OutsideWall();
        Slab(0, -4, 4, -1);
        Window(2, 0);
        Guid before = Plan(-1, -5, 5, 1, 20, 0);
        Look("Layer 4", ("colour", "own"));
        Look(ObjectKind.Slab, Floor, "Layer 1", ("colour", "own"));
        Guid after = Plan(-1, -5, 5, 1, 40, 0);
        foreach (PartKind kind in new[] { PartKind.Fill, PartKind.Cut })
        {
            Assert.That(Sizes(after, kind), Is.EqualTo(Sizes(before, kind)).Within(1e-3), kind.ToString());
        }

        static double[] Sizes(Guid drawing, PartKind kind) => [.. Parts(drawing, kind).Select(p => p.GetBoundingBox(true).Diagonal.Length).Order()];
    }

    /// <summary>A niche reaches only some of the layers, so the others have nothing to cut.</summary>
    [TestCase("_Exterior")]
    [TestCase("_Interior")]
    public void AnOpeningThatIsNotAsDeepAsTheWallCutsOnlySomeLayers(string alignment)
    {
        Guid wall = OutsideWall();
        Guid niche = Opening(2, 0);
        Edit(Edits.Change(ObjectKind.Opening, [niche], "alignment", alignment[1..].ToLowerInvariant()), Edits.Change(ObjectKind.Opening, [niche], "cut_depth", 0.05));
        double before = Volume(wall);
        Look("Layer 4", ("colour", "own"));
        Assert.That(Parts(wall).Count(p => p.Shape is Brep), Is.EqualTo(4));
        AssertVolume(wall, before);
    }

    [Test]
    public void TheChoicesOfThePrintWidthAndTheLineType()
    {
        Guid column = Column(1, 1);
        ObjectAttributes After(params (string, string)[] typed)
        {
            Look(ObjectKind.Column, ColumnStyle, "", typed);
            return Parts(column)[0].Look;
        }
        Assert.That(After(("print_width", "no_print")).PlotWeight, Is.LessThan(0));
        Assert.That(After(("print_width", "default")).PlotWeight, Is.Zero);
        Assert.That(After(("print_width", "hairline")).PlotWeight, Is.GreaterThan(0).And.LessThan(0.05));
        Assert.That(After(("print_width", "by_layer")).PlotWeightSource, Is.EqualTo(ObjectPlotWeightSource.PlotWeightFromLayer));
        Assert.That(After(("print_colour", "by_display")).PlotColorSource, Is.EqualTo(ObjectPlotColorSource.PlotColorFromDisplay));
        Assert.That(After(("colour", "by_material")).ColorSource, Is.EqualTo(ObjectColorSource.ColorFromMaterial));
        ObjectAttributes line = After(("line_type", "own:Continuous"), ("line_type_scale", "own"), ("line_type_scale_own", "2.5"));
        Assert.That((line.LinetypeSource, line.LinetypePatternScale), Is.EqualTo((ObjectLinetypeSource.LinetypeFromObject, 2.5)));
        Assert.That(After(("section_style", "by_clipping_plane")).SectionAttributesSource, Is.EqualTo(ObjectSectionAttributesSource.FromSectioner));
        ObjectAttributes none = After([.. new[] { "print_width", "print_colour", "colour", "line_type", "line_type_scale", "section_style" }.Select(k => (k, "by_object"))]);
        Assert.That((none.PlotWeightSource, none.ColorSource, none.LinetypeSource), Is.EqualTo(
            (ObjectPlotWeightSource.PlotWeightFromParent, ObjectColorSource.ColorFromParent, ObjectLinetypeSource.LinetypeFromParent)));
    }

    [Test]
    public void IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity()
    {
        Guid column = Column(1, 1);
        int Density(params (string, string)[] typed)
        {
            Look(ObjectKind.Column, ColumnStyle, "", typed);
            return Parts(column).First(p => p.Shape is Brep).Look.WireDensity;
        }
        int off = Parts(column).First(p => p.Shape is Brep).Look.WireDensity;
        Assert.That(off, Is.LessThanOrEqualTo(0), "none, as a column has them");
        Assert.That(Density(("isocurves", "own"), ("isocurves_own", "4")), Is.EqualTo(4));
        Assert.That(Density(("isocurves_own", "0")), Is.Zero);
        Assert.That(Density(("isocurves", "by_object")), Is.EqualTo(off));
    }

    [Test]
    public void IsocurvesOfARoofAreOffAsTheyStartAndTheStyleCanTurnThemOnWithADensity()
    {
        Guid roof = Make("_-Roof 0,0 10,6 _Enter", ObjectKind.Roof);
        int Density(params (string, string)[] typed)
        {
            Look(ObjectKind.Roof, "Concrete roof 365 mm", "", typed);
            return Parts(roof).First(p => p.Shape is Brep).Look.WireDensity;
        }
        int off = Parts(roof).First(p => p.Shape is Brep).Look.WireDensity;
        Assert.That(off, Is.LessThanOrEqualTo(0), "none as it starts");
        Assert.That(Density(("isocurves", "own"), ("isocurves_own", "4")), Is.EqualTo(4));
        Assert.That(Density(("isocurves_own", "0")), Is.Zero);
        Assert.That(Density(("isocurves", "by_object")), Is.EqualTo(off));
    }

    [TestCaseSource(nameof(Kinds))]
    public void EveryKindOfObjectFollowsItsStyle(object of)
    {
        ObjectKind kind = (ObjectKind)of;
        (Guid id, string style) = One(kind);
        string home = OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(id).Attributes.LayerIndex].FullPath);
        OneAction(() => Look(kind, style, "", ("colour", "own"), ("colour_own", "#c04020"), ("layer", "own"), ("layer_own", $"{home}::Styled")));
        (string Name, ObjectAttributes Look, GeometryBase Shape)[] parts = Parts(id);
        Assert.That(parts, Is.Not.Empty);
        Assert.That(parts.Where(p => p.Name != "Hatch").Select(p => Hex(p.Look.ObjectColor)), Is.All.EqualTo("#c04020"));
        Assert.That(parts.Select(p => LayerOf(p.Look)), Is.All.EqualTo($"{home}::Styled"));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(id).Attributes.LayerIndex].FullPath), Is.EqualTo(home));
        Look(kind, style, "", ("visible", "hidden"));
        Assert.That(OnRhino.Get(() => PartLooks.Shown((InstanceObject)Doc.Objects.FindId(id)).Count()), Is.Zero);
    }

    /// <summary>The window only offers parts that the objects have.</summary>
    [TestCase(ObjectKind.Window, "Frame", "Sash", "Glazing", "Glazing bars", "Sill", "Hardware")]
    [TestCase(ObjectKind.Railing, "Posts", "Top rail", "Infill")]
    [TestCase(ObjectKind.CurtainWall, "Frame members", "Panels")]
    public void EachPartOfAStyleHasItsOwnLook(object of, params string[] names)
    {
        ObjectKind kind = (ObjectKind)of;
        (Guid id, string style) = One(kind);
        if (kind == ObjectKind.Window)
        {
            InWindow(kind, draft => new WindowsDialog(Doc, draft), (w, _) =>
            {
                w.Select(style);
                foreach ((string key, string value) in new[] { ("leaf_depth", "100 mm"), ("glass_thickness", "24 mm"), ("bar_rows", "1"), ("interior_sill", "Yes"), ("exterior_sill", "Yes"), ("handle", "Yes") })
                {
                    w.Type(key, value);
                }
            });
        }
        Assert.That(Parts(id).Select(p => p.Name).Distinct(), Is.EquivalentTo(names), "the parts that there are");
        for (int i = 0; i < names.Length; i++)
        {
            Look(kind, style, names[i], ("colour", "own"), ("colour_own", $"#0000{i + 1:x2}"));
        }
        Assert.That(Parts(id).Select(p => (p.Name, Hex(p.Look.ObjectColor))).Distinct(), Is.EquivalentTo(names.Select((n, i) => (n, $"#0000{i + 1:x2}"))));
    }

    /// <summary>Everything that the lists offer is something that the core takes, for the whole and for a part.</summary>
    [TestCaseSource(nameof(WithTables))]
    public void EveryChoiceInTheWindowCanBeMade(object of) => OnRhino.Do(() =>
    {
        ObjectKind kind = (ObjectKind)of;
        bool hasBody = kind is not (ObjectKind.Space or ObjectKind.Tag or ObjectKind.Guide or ObjectKind.Table);
        using PreviewConduit preview = new(Doc);
        StyleDraft draft = new(Models.For(Doc), preview, kind);
        using StylesWindow window = WindowOf(kind, draft);
        string[] starts = ["by_object"];
        (string Key, string[] Choices)[] all =
        [
            ("layer", ["own"]), ("visible", ["by_layer", "hidden"]), ("colour", ["by_layer", "own", .. hasBody ? ["by_material"] : Array.Empty<string>()]),
            ("line_type", ["by_layer", "own:Continuous"]), ("line_type_scale", ["own"]),
            ("print_colour", ["by_layer", "by_display", "own"]), ("print_width", ["by_layer", "default", "hairline", "no_print", "own"]),
            .. hasBody ? [("material", ["by_layer"]), ("section_style", ["by_layer", "by_clipping_plane", "own"])] : Array.Empty<(string, string[])>(),
        ];
        foreach (StylePart part in draft.Styles[0].Parts().Prepend(new StylePart("", "")).ToArray())
        {
            window.Looks.Choose(part.Name);
            string[] more = part.Name.Length > 0 ? ["by_parent"] : [];
            foreach ((string key, string[] choices) in all)
            {
                foreach (string choice in choices.Concat(starts).Concat(more))
                {
                    window.Looks.Type(key, choice);
                    Assert.That(window.Message, Is.Empty, $"{part.Name} {key} {choice}");
                    Choice now = draft.Styles[0].Looks(part.Name).GetValueOrDefault(key) ?? new Choice(part.Name.Length > 0 && key != "material" ? "by_parent" : "by_object");
                    Assert.That(now.From, Is.EqualTo(choice.Split(':')[0]), $"{part.Name} {key}");
                }
            }
        }
        Assert.That(draft.Styles[0].Attributes?.Own, Is.Null.Or.Empty, "all is as it started");
    });

    [Test]
    public void TheChangeShowsWhileTheWindowIsOpenAndCancelPutsItBack()
    {
        Guid wall = OutsideWall();
        Show("Front", new BoundingBox(0, -1, 0, 4, 1, 2.7));
        string before = State();
        Point3d middle = new(2.03, 0, 1.33);
        System.Drawing.Color old = Colour("Front", middle, "Shaded");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            StyleDraft draft = new(Models.For(Doc), preview);
            using StylesDialog window = new(Doc, draft);
            window.Select(Outside);
            window.Looks.Type("colour", "own");
            window.Looks.Type("colour_own", "#ff0000");
            Assert.That(preview.Made!.Ids, Is.EqualTo(new[] { wall }));
            Assert.That(PreviewConduit.Hides(wall), Is.True);
            System.Drawing.Color now = Colour("Front", middle, "Shaded");
            Assert.That((now.R - now.G, now.R - now.B), Is.GreaterThan((60, 60)), $"it is red now: {now}");
            window.Looks.Type("visible", "hidden");
            Assert.That(IsSeen("Front", middle), Is.False);
        });
        Assert.That(Colour("Front", middle, "Shaded"), Is.EqualTo(old));
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void ATableHasTheLooksOfItsStyle()
    {
        TableContent content = new("T", ["A"], [], null, 3, "#000000")
        {
            Looks = new() { [""] = new() { ["colour"] = Choice.Of("#c04020"), ["layer"] = Choice.Of("Tables::Styled") } },
        };
        Guid table = OnRhino.Get(() => TableBlocks.Add(Doc, content, Guid.NewGuid(), 1, Point3d.Origin, ActiveSpace.ModelSpace, Guid.Empty));
        Assert.That(Parts(table).Select(p => (Hex(p.Look.ObjectColor), LayerOf(p.Look))), Is.All.EqualTo(("#c04020", "Tables::Styled")));
    }

    /// <summary>Rhino's page for one object names the block, and that says what the object is.</summary>
    [Test]
    public void TheBlockOfAnObjectSaysWhatItIs() => Assert.That(OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(One(ObjectKind.CurtainWall).Id)).InstanceDefinition.Name), Does.StartWith("Curtain wall - Curva Lite "));

    [Test]
    public void PicturesOfAttributes()
    {
        string folder = Folder;
        AddMaterial(Brick, System.Drawing.Color.Firebrick);
        OutsideWall();
        Window(2, 0);
        Slab(0, -3, 4, -0.2);
        Look("Layer 4", ("layer", "own"), ("layer_own", Render), ("colour", "own"), ("colour_own", "#c04020"), ("material", "own:Brick"), ("section_style", "own"), ("pattern", "Solid"));
        Look("Layer 3", ("colour", "own"), ("colour_own", "#e0c040"), ("section_style", "own"), ("pattern", "Grid"));
        Look(ObjectKind.Slab, Floor, "Layer 1", ("colour", "own"), ("colour_own", "#806040"));
        Look(ObjectKind.Window, OneLeafStyle(), "Frame", ("colour", "own"), ("colour_own", "#206080"));
        Show("Perspective", new BoundingBox(0, -3, -0.3, 4, 0.2, 2.7));
        Save("attributes-shaded", "Perspective", "Shaded");
        Save("attributes-rendered", "Perspective", "Rendered");
        OnRhino.Do(() => Doc.Objects.AddClippingPlane(new Plane(new Point3d(2, 0, 0), -Vector3d.XAxis), 10, 10, View("Perspective").ActiveViewportID));
        Save("attributes-clipped", "Perspective", "Shaded");
        foreach (ObjectKind kind in new[] { ObjectKind.Wall, ObjectKind.Window, ObjectKind.Space })
        {
            Eto.Forms.Form window = OnRhino.Get(() =>
            {
                using PreviewConduit preview = new(Doc);
                StylesWindow dialog = WindowOf(kind, new StyleDraft(Models.For(Doc), preview, kind));
                if (kind != ObjectKind.Space)
                {
                    dialog.Looks.Type("section_style", "own");
                }
                Eto.Forms.TabControl tabs = dialog.Children.OfType<Eto.Forms.TabControl>().Single();
                tabs.SelectedIndex = 1;
                Eto.Forms.Control content = dialog.Content;
                dialog.Content = null;
                Eto.Forms.Form made = new() { Content = content, ClientSize = new Eto.Drawing.Size(760, 720), ShowActivated = false, Title = dialog.Title };
                made.Show();
                return made;
            });
            Picture(window, $"attributes-window-{kind}.png");
        }
        Assert.That(System.IO.File.Exists(Path.Combine(folder, "attributes-shaded.png")), Is.True);
    }

    private static string OneLeafStyle() => Setting(Ids(ObjectKind.Window)[0], "style")!.GetValue<string>();

    /// <summary>An own field of the style, with a value for all objects of it, in the window of styles of every kind that has a body.</summary>
    [TestCase(ObjectKind.Slab, "slab")]
    [TestCase(ObjectKind.Column, "column")]
    [TestCase(ObjectKind.Beam, "beam")]
    [TestCase(ObjectKind.Stair, "stair")]
    [TestCase(ObjectKind.Railing, "railing")]
    [TestCase(ObjectKind.CurtainWall, "curtain wall")]
    public void AStyleOfEveryKindHasOwnFieldsAndItsObjectsShowTheValueAndCanHaveAnotherOne(object of, string name)
    {
        ObjectKind kind = (ObjectKind)of;
        (Guid id, string style) = One(kind);
        InWindow(kind, draft => WindowOf(kind, draft), (window, _) =>
        {
            window.Select(style);
            Assert.That(window.FieldList!.Add(new FieldDefinition("Fire rating", "General", "text", "", [name], [])), Is.Null);
            Assert.That(window.FieldList.Type("Fire rating", "EI30"), Is.Null);
            Assert.That(window.Message, Is.Empty);
        });
        string Shown() => OnRhino.Get(() =>
        {
            FieldsPage page = new();
            page.Show(Doc, [id]);
            return page.Values.GetValueOrDefault("Fire rating", "(no field)");
        });
        Assert.That(Shown(), Is.EqualTo("EI30"), "the value of the style");
        OnRhino.Do(() =>
        {
            FieldsPage page = new();
            page.Show(Doc, [id]);
            Assert.That(page.Type("Fire rating", "EI60"), Is.Null);
        });
        Assert.That(Shown(), Is.EqualTo("EI60"), "the value of the object goes first");
    }
}
