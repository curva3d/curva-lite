using System.Drawing;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Gh;
using CurvaLite.UI;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Styles made from Grasshopper files, as docs/behaviour/42-grasshopper-styles.md says. The files are made here, by code.</summary>
public sealed class GrasshopperStyleTests : MembersTest
{
    private const string Style = "Box from Grasshopper";

    [SetUp]
    public void Prepare()
    {
        GhRunner.Reset();
        GhRunner.Seconds = 60;
        GhTrust.Reset();
        GhTrust.Ask = _ => true;
        OnRhino.Do(GhLoader.Ensure);
    }

    [TearDown]
    public void Restore() => GhRunner.Seconds = 60;

    private static IGH_DocumentObject Find(string name)
    {
        IGH_ObjectProxy proxy = Instances.ComponentServer.ObjectProxies.First(p => p.Desc.Name == name && !p.Obsolete);
        return proxy.CreateInstance();
    }

    private static T Put<T>(GH_Document document, T item, float x, float y)
        where T : IGH_DocumentObject
    {
        item.CreateAttributes();
        item.Attributes.Pivot = new PointF(x, y);
        document.AddObject(item, false);
        return item;
    }

    private static GH_NumberSlider Slider(GH_Document document, string name, decimal value, decimal low, decimal high, float y)
    {
        GH_NumberSlider slider = Put(document, new GH_NumberSlider(), 0, y);
        slider.NickName = name;
        slider.Slider.Minimum = low;
        slider.Slider.Maximum = high;
        slider.Slider.DecimalPlaces = 3;
        slider.SetSliderValue(value);
        return slider;
    }

    /// <summary>A curve that the definition holds. An output is what has something in front of it, so this is wired into one.</summary>
    private static Param_Curve Drawn(GH_Document document, Curve curve, float y)
    {
        Param_Curve source = Put(document, new Param_Curve { NickName = "Drawn" }, 700, y);
        source.PersistentData.Append(new GH_Curve(curve));
        return source;
    }

    /// <summary>A box as wide as the first slider and as high as the second, with its volume.</summary>
    internal static byte[] BoxFile(string name, string second = "Height", bool asList = false, bool symbol = false, bool profile = false)
    {
        return OnRhino.Get(() =>
        {
            GH_Document document = new();
            IGH_Param width;
            if (asList)
            {
                GH_ValueList list = Put(document, new GH_ValueList { NickName = "Width" }, 0, 0);
                list.ListItems.Clear();
                list.ListItems.Add(new GH_ValueListItem("Narrow", "0.2"));
                list.ListItems.Add(new GH_ValueListItem("Wide", "0.6"));
                list.ListItems[1].Selected = true;
                width = list;
            }
            else
            {
                width = Slider(document, "Width", 0.4m, 0.1m, 1m, 0);
            }
            GH_NumberSlider height = Slider(document, second, 3m, 1m, 6m, 50);
            IGH_Component sideX = Put(document, (IGH_Component)Find("Construct Domain"), 200, 0);
            IGH_Component sideZ = Put(document, (IGH_Component)Find("Construct Domain"), 200, 50);
            IGH_Component box = Put(document, (IGH_Component)Find("Center Box"), 400, 0);
            IGH_Component area = Put(document, (IGH_Component)Find("Multiplication"), 500, 100);
            IGH_Component volume = Put(document, (IGH_Component)Find("Multiplication"), 600, 100);
            area.Params.Input[0].AddSource(width);
            area.Params.Input[1].AddSource(width);
            volume.Params.Input[0].AddSource(area.Params.Output[0]);
            volume.Params.Input[1].AddSource(height);
            sideX.Params.Input[1].AddSource(width);
            sideZ.Params.Input[1].AddSource(height);
            box.Params.Input[1].AddSource(sideX.Params.Output[0]);
            box.Params.Input[2].AddSource(sideX.Params.Output[0]);
            box.Params.Input[3].AddSource(sideZ.Params.Output[0]);
            Param_Brep solid = Put(document, new Param_Brep { NickName = "Box" }, 800, 0);
            solid.AddSource(box.Params.Output[0]);
            Param_Number number = Put(document, new Param_Number { NickName = "Volume" }, 800, 50);
            number.AddSource(volume.Params.Output[0]);
            if (symbol)
            {
                // A flat line beside the box, as a definition brings its own symbol for plans.
                Param_Curve line = Put(document, new Param_Curve { NickName = "Symbol" }, 800, 100);
                line.AddSource(Drawn(document, new LineCurve(new Point3d(-0.4, 1, 0), new Point3d(0.4, 1, 0)), 100));
            }
            if (profile)
            {
                // A pointed hole of one square metre, upright across the door.
                Param_Curve curve = Put(document, new Param_Curve { NickName = "Profile" }, 800, 150);
                curve.AddSource(Drawn(document, new PolylineCurve([new Point3d(-0.5, 0, 0), new Point3d(0.5, 0, 0), new Point3d(0, 0, 2), new Point3d(-0.5, 0, 0)]), 150));
            }
            string path = File(name);
            Assert.That(new Grasshopper.Kernel.GH_DocumentIO(document).SaveQuiet(path), Is.True);
            return System.IO.File.ReadAllBytes(path);
        });
    }

    /// <summary>The volume of the box that the test definition makes. Its box reaches the width in every direction from its centre, so it is twice as wide and as high as the sliders say.</summary>
    private static double BoxVolume(double width, double height) => 8 * width * width * height;

    /// <summary>The volume of the geometry of the block, and what the block is made of when it is not what was meant.</summary>
    private static void Volumes(Guid id, double volume) => Assert.That(Volume(id), Is.EqualTo(volume).Within(1e-5), OnRhino.Get(() =>
        Doc.Objects.FindId(id) is Rhino.DocObjects.InstanceObject block
            ? string.Join("; ", block.InstanceDefinition.GetObjects().Select(o => $"{o.Geometry.GetType().Name} {o.Geometry.GetBoundingBox(true)}"))
            : "no block"));

    private static string Refusal(Action action)
    {
        try
        {
            action();
        }
        catch (GhException e)
        {
            return e.Message;
        }
        return "";
    }

    private static GhStyle Read(string name, byte[]? bytes = null) => OnRhino.Get(() => GhReader.Read(name, bytes ?? BoxFile(name)));

    private static GhStyle ReadWith(string name, string second, bool asList = false) => OnRhino.Get(() => GhReader.Read(name, BoxFile(name, second, asList)));

    /// <summary>Add the style as the wizard does: the user made it from this file, so the definition may run.</summary>
    private void AddStyle(GhStyle style, string name = Style, ObjectKind kind = ObjectKind.Column)
    {
        GhTrust.Grant(style);
        Edit(Edits.AddStyle(GhStyleDialogs.Basis(kind, name, style), kind));
    }

    private Guid Placed(double x, double y) => Column(x, y, $"_Style=\"{Style}\"");

    [Test]
    public void TheWizardReadsTheInputsTheGeometryAndTheNumbers()
    {
        GhStyle style = Read("box.gh");
        Assert.That(style.Inputs.Select(i => (i.Name, i.Kind, i.Editable)), Is.EqualTo(new[] { ("Width", "slider", "style"), ("Height", "slider", "style") }));
        Assert.That(style.Inputs[0].Min, Is.EqualTo(0.1));
        Assert.That(style.Pieces.Select(p => (p.Name, p.Model, p.Plan, p.Preview)), Is.EqualTo(new[] { ("Box", true, true, true) }));
        Assert.That(style.Outputs.Select(o => (o.Name, o.Shown)), Is.EqualTo(new[] { ("Volume", false) }));
    }

    [Test]
    public void AFileWithoutInputsOrOutputsAndAFileThatIsNotOneAreRefused()
    {
        byte[] empty = OnRhino.Get(() =>
        {
            string path = File("empty.gh");
            Assert.That(new Grasshopper.Kernel.GH_DocumentIO(new GH_Document()).SaveQuiet(path), Is.True);
            return System.IO.File.ReadAllBytes(path);
        });
        Assert.That(Refusal(() => Read("empty.gh", empty)), Is.EqualTo("The definition needs at least one input and one output."));
        Assert.That(Refusal(() => Read("junk.gh", [1, 2, 3])), Is.EqualTo("This file can't be read as a Grasshopper definition."));
    }

    [Test]
    public void TheWizardGoesThroughItsFourStepsAndRefusesWhatIsMissing()
    {
        string path = File("wizard.gh");
        System.IO.File.WriteAllBytes(path, BoxFile("wizard.gh"));
        OnRhino.Do(() =>
        {
            using GhWizard wizard = new(Doc, "Column", null, [ColumnStyle]);
            wizard.Next();
            Assert.That((wizard.Step, wizard.Message), Is.EqualTo((1, "Pick a Grasshopper file first.")));
            wizard.Open(path);
            Assert.That(wizard.Picture.Drawn.Sum(d => d.Lines.Length), Is.GreaterThan(10), "a preview as soon as the file is read: " + wizard.Picture.Message + wizard.Message);
            wizard.Next();
            Assert.That((wizard.Step, wizard.Name), Is.EqualTo((2, "wizard")), "the name starts as that of the file");
            wizard.SetName("");
            wizard.Next();
            Assert.That((wizard.Step, wizard.Message), Is.EqualTo((2, "The style needs a name.")));
            wizard.SetName(ColumnStyle);
            wizard.Next();
            Assert.That(wizard.Message, Does.Contain("already a style"));
            wizard.SetName(Style);
            wizard.Next();
            wizard.SetPiece("Box", true, false);
            wizard.Next();
            Assert.That((wizard.Step, wizard.Message), Is.EqualTo((3, "Tick at least one piece for Preview.")));
            wizard.SetPiece("Box", true, true);
            wizard.Next();
            wizard.SetEditable("Width", "object");
            wizard.SetShown("Volume", true);
            wizard.Back();
            Assert.That(wizard.Step, Is.EqualTo(3));
            Assert.That(wizard.Chosen!.Inputs[0].Editable, Is.EqualTo("object"));
        });
        OnRhino.Do(() => new GhWizard(Doc, "Column", null, []).Open(File("missing.gh")));
    }

    [Test]
    public void AColumnOfTheStyleIsTheShapeThatTheDefinitionMakesAndASecondRunIsNotNeeded()
    {
        GhStyle style = Read("box.gh");
        OneAction(() => AddStyle(style));
        Guid[] all = [];
        all = [.. Enumerable.Range(0, 5).Select(i => Placed(i * 2, 0))];
        foreach (Guid column in all)
        {
            Volumes(column, BoxVolume(0.4, 3));
        }
        Assert.That(GhRunner.Runs, Is.EqualTo(1), "equal columns share one run");
        string[] kept = OnRhino.Get(() => Doc.InstanceDefinitions.Where(Definitions.IsOurs).Select(d => d.Name).ToArray());
        Assert.That(kept.Count(n => n.Contains("Column")), Is.EqualTo(1), string.Join(", ", kept));
        Assert.That(GhTrust.Asked, Is.EqualTo(0), "a style that the user made is trusted");
    }

    /// <summary>Description 46: a door of a Grasshopper style is the shape that the definition makes, and the wall has the hole of an opening. Not run yet.</summary>
    [Test]
    public void ADoorOfTheStyleIsTheShapeThatTheDefinitionMakesAndItsWallIsCutByTheHole()
    {
        GhStyle style = Read("door.gh");
        GhTrust.Grant(style);
        DoorStyle basis = (DoorStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Door).First());
        Edit(Edits.AddStyle(basis with { Name = "Made door", Grasshopper = style }, ObjectKind.Door));
        Wall(0, 0, 6, 0);
        Guid door = Make("_-Door _Style=\"Made door\" 2,0 2,1 _Enter", ObjectKind.Door);
        Volumes(door, BoxVolume(0.4, 3));
        Assert.That(GhRunner.Runs, Is.EqualTo(1));
        // The size of its hole is the box of what was made, and the core has it.
        Assert.That(OnRhino.Get(() => Models.For(Doc).Get(door)!.Record.Text), Does.Contain("\"hole_box\""));
    }

    [Test]
    public void TheStyleValueChangesAllColumnsAndTheObjectValueOnlyItsOwn()
    {
        GhStyle style = Read("box.gh") with { };
        style = style with { Inputs = [style.Inputs[0] with { Editable = "style" }, style.Inputs[1] with { Editable = "object" }] };
        AddStyle(style);
        Guid first = Placed(0, 0), second = Placed(3, 0);
        OneAction(() => Edit(Edits.SetMemberValues([first], new JsonObject { ["Height"] = 5.0 })));
        Volumes(first, BoxVolume(0.4, 5));
        Volumes(second, BoxVolume(0.4, 3));
        GhStyle wider = style with { Inputs = [style.Inputs[0] with { Value = JsonValue.Create(0.6) }, style.Inputs[1]] };
        OneAction(() => Edit(Edits.ChangeStyle(Style, new ProfileStyle("column", Style, new Profile("rectangle", 0.3, 0.3, 0.008, 0.012, 0.008), "reinforced_concrete", 3.0) { Grasshopper = wider }, ObjectKind.Column)));
        Volumes(first, BoxVolume(0.6, 5));
        Volumes(second, BoxVolume(0.6, 3));
    }

    [Test]
    public void ADefinitionThatFailsOrTakesTooLongLeavesTheShapeAndTellsTheUser()
    {
        GhStyle style = Read("box.gh");
        style = style with { Inputs = [style.Inputs[0], style.Inputs[1] with { Editable = "object" }] };
        AddStyle(style);
        Guid column = Placed(0, 0);
        GhRunner.Seconds = 0;
        Edit(Edits.SetMemberValues([column], new JsonObject { ["Height"] = 4.0 }));
        Volumes(column, BoxVolume(0.4, 3));
        Assert.That(OnRhino.Get(() => RhinoApp.CommandHistoryWindowText), Does.Contain("took longer than 0 seconds"));
    }

    [Test]
    public void AFileFromSomebodyElseRunsNothingWhenItOpensAndAsksOnceBeforeTheFirstRun()
    {
        GhStyle style = Read("box.gh");
        style = style with { Inputs = [style.Inputs[0], style.Inputs[1] with { Editable = "object" }] };
        AddStyle(style);
        Guid column = Placed(0, 0);
        string file = File("grasshopper-column.3dm");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(Rhino.UnitSystem.Meters);
        GhRunner.Reset();
        GhTrust.Reset();
        GhTrust.Ask = _ => false;
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
        Assert.That(State(), Is.EqualTo(before), "the shape stays as the file has it");
        Assert.That((GhRunner.Runs, GhTrust.Asked), Is.EqualTo((0, 0)), "opening runs nothing and asks nothing");
        Volumes(column, BoxVolume(0.4, 3));
        Edit(Edits.SetMemberValues([column], new JsonObject { ["Height"] = 4.0 }));
        Edit(Edits.SetMemberValues([column], new JsonObject { ["Height"] = 5.0 }));
        Assert.That((GhRunner.Runs, GhTrust.Asked), Is.EqualTo((0, 1)), "asked once, and a no is kept");
        Volumes(column, BoxVolume(0.4, 3));
        GhTrust.Reset();
        GhTrust.Ask = text =>
        {
            Assert.That(text, Does.Contain("scripts").And.Contain("trust"));
            return true;
        };
        Edit(Edits.SetMemberValues([column], new JsonObject { ["Height"] = 4.0 }));
        Volumes(column, BoxVolume(0.4, 4));
    }

    [Test]
    public void ABeamStyleGetsTheLengthOfEachBeamAndEqualBeamsShareARun()
    {
        GhStyle style = ReadWith("beam.gh", "Length");
        // Whoever else sets the Length of a beam, the beam's own length wins and nobody can make it editable.
        style = style with { Inputs = [style.Inputs[0] with { Editable = "object" }, style.Inputs[1] with { Editable = "object" }] };
        AddStyle(style, "Box beam", ObjectKind.Beam);
        Assert.That(OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Beam).OfType<ProfileStyle>().First(s => s.Name == "Box beam").Grasshopper!.Inputs.Single(i => i.Name == "Length").Editable), Is.EqualTo("definition"));
        Guid first = Beam("0,0,3", "4,0,3", "_Style=\"Box beam\""), second = Beam("0,2,3", "4,2,3", "_Style=\"Box beam\""), longer = Beam("0,4,3", "6,4,3", "_Style=\"Box beam\"");
        Volumes(first, BoxVolume(0.4, 4));
        Volumes(second, BoxVolume(0.4, 4));
        Volumes(longer, BoxVolume(0.4, 6));
        Assert.That(GhRunner.Runs, Is.EqualTo(2), "one run for the beams of 4 and one for the beam of 6");
    }

    [Test]
    public void AValueListIsADropDownOfItsItemsAndTheObjectChoosesOne()
    {
        GhStyle style = ReadWith("list.gh", "Height", asList: true);
        GhInput width = style.Inputs.Single(i => i.Name == "Width");
        Assert.That((width.Kind, width.Items, width.Default.GetValue<double>()), Is.EqualTo(("list", new[] { "Narrow", "Wide" }, 1.0)));
        style = style with { Inputs = [width with { Editable = "object" }, style.Inputs.Single(i => i.Name == "Height")] };
        AddStyle(style);
        Guid column = Placed(0, 0);
        Volumes(column, BoxVolume(0.6, 3));
        Edit(Edits.SetMemberValues([column], new JsonObject { ["Width"] = 0.0 }));
        Volumes(column, BoxVolume(0.2, 3));
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Column);
            page.Show(Doc, [column]);
            Eto.Forms.DropDown list = (Eto.Forms.DropDown)page.GhValues!.Editors["Width"];
            Assert.That((list.Items.Select(i => i.Text), list.SelectedIndex), Is.EqualTo((new[] { "Narrow", "Wide" }, 0)));
        });
    }

    [Test]
    public void TheStyleWindowSetsTheInputsOfTheStyleAndTheListHasARightClickMenu()
    {
        GhStyle style = Read("box.gh");
        style = style with { Inputs = [style.Inputs[0] with { Editable = "style" }, style.Inputs[1] with { Editable = "definition" }] };
        AddStyle(style);
        Guid column = Placed(0, 0);
        InWindow(ObjectKind.Column, (window, draft) =>
        {
            Assert.That(window.ListNew!.Items.Select(i => i.Text), Is.EqualTo(new[] { "Object style", "Grasshopper style" }));
            window.Select(Style);
            Assert.That(window.StyleInputs.Keys, Is.EqualTo(new[] { "Width" }), "only the inputs that the style sets");
            Assert.That(window.Values.Select(v => v.Label), Has.None.Matches<string>(l => l.Contains("Size") || l == "Steel section"), "the definition makes the shape, so there are no sizes");
            ((Eto.Forms.NumericStepper)window.StyleInputs["Width"]).Value = 0.6;
        });
        Volumes(column, BoxVolume(0.6, 3));
    }
    [Test]
    public void ATrustBelongsToTheDefinitionByItsHashAndNotToAPath()
    {
        GhStyle first = Read("trust-a.gh"), other = Read("trust-b.gh");
        Assert.That(GhTrust.Hash(first), Has.Length.EqualTo(64).And.Match("^[0-9A-F]+$"));
        Assert.That(GhTrust.Hash(first), Is.Not.EqualTo(GhTrust.Hash(other)), "two definitions");
        GhTrust.Reset();
        int asked = 0;
        GhTrust.Ask = _ =>
        {
            asked++;
            return true;
        };
        Assert.That(GhTrust.IsTrusted(first), Is.False, "nothing is trusted before the user said yes");
        Assert.That(Refusal(() => GhRunner.Run("trust-key", first, new Dictionary<string, JsonNode>())), Does.Contain("not been allowed"));
        Assert.That(GhRunner.Runs, Is.EqualTo(0), "not even a preview runs");
        Assert.That(GhTrust.Allowed(first), Is.True);
        Assert.That(GhTrust.Allowed(first), Is.True);
        Assert.That(asked, Is.EqualTo(1), "one question for a definition");
        GhTrust.ForgetSession();
        Assert.That(GhTrust.Allowed(first), Is.True);
        Assert.That(asked, Is.EqualTo(1), "a yes is kept in the settings by the hash");
        Assert.That(GhTrust.Allowed(other), Is.True);
        Assert.That(asked, Is.EqualTo(2), "another definition asks again");
        byte[] changed = first.Bytes();
        changed[^1] ^= 1;
        GhStyle edited = first with { File = Convert.ToBase64String(changed) };
        Assert.That(GhTrust.IsTrusted(edited), Is.False, "a changed definition is not trusted, whatever its name");
        GhTrust.Ask = _ => false;
        Assert.That(GhTrust.Allowed(edited), Is.False);
        Assert.That(GhTrust.Allowed(edited), Is.False, "a no is kept for the session");
        Assert.That(GhTrust.IsTrusted(first), Is.True, "the first one is still trusted");
    }

    [Test]
    public void EscCountsOnlyWhenRhinoIsTheProgramInFront()
    {
        // The window in front of the test run is not Rhino's, or it is; either way the answer must be the same as the process check.
        IntPtr front = GetForegroundWindow();
        _ = GetWindowThreadProcessId(front, out uint process);
        Assert.That(GhRunner.RhinoIsInFront(), Is.EqualTo(front != IntPtr.Zero && process == (uint)System.Environment.ProcessId));
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [Test]
    public void TheStyleListShowsTheTwoWaysToMakeAStyleAndEditsOne()
    {
        GhStyle style = Read("box.gh");
        AddStyle(style);
        InWindow(ObjectKind.Column, (window, draft) =>
        {
            GhStyleDialogs.Show = wizard =>
            {
                wizard.Open(File("box.gh"));
                wizard.SetName("From the list");
                return wizard.Chosen;
            };
            window.NewGrasshopper();
            Assert.That(draft.Styles.Select(s => s.Name), Does.Contain("From the list"));
            window.Select(Style);
            Assert.That(window.Chosen!.Grasshopper, Is.Not.Null);
            Assert.That(window.Message, Does.Contain("box.gh"));
            GhStyleDialogs.Show = null;
        });
    }

    [Test]
    public void ThePropertiesShowTheValuesOfTheObjectAndTheNumbersOfTheDefinition()
    {
        GhStyle style = Read("box.gh");
        style = style with { Inputs = [style.Inputs[0], style.Inputs[1] with { Editable = "object" }], Outputs = [new GhOutput("Volume", true)] };
        AddStyle(style);
        Guid column = Placed(0, 0);
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Column);
            page.Show(Doc, [column]);
            Assert.That(page.GhValues!.Rows.Select(r => (r.Name, r.IsReadOnly)), Is.EqualTo(new[] { ("Height", false), ("Volume", true) }));
            Assert.That(page.GhValues.Rows[1].Text, Is.EqualTo("0.48"));
        });
    }

    [Test]
    public void EscAtTheParametersMakesNoStyle()
    {
        System.IO.File.WriteAllBytes(File("esc.gh"), BoxFile("esc.gh"));
        TypeThenEscape($"_-GrasshopperStyle \"{File("esc.gh")}\" Esc");
        Assert.That(OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Column).OfType<ProfileStyle>().Any(s => s.Name == "Esc")), Is.False);
    }

    [Test]
    public void TheHyphenatedCommandMakesTheStyleWithoutWindows()
    {
        System.IO.File.WriteAllBytes(File("typed.gh"), BoxFile("typed.gh"));
        OneAction(() => Type($"_-GrasshopperStyle \"{File("typed.gh")}\" Typed _EditableHeight=Object _ShowVolume=Yes _Enter"));
        ProfileStyle? made = OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Column).OfType<ProfileStyle>().FirstOrDefault(s => s.Name == "Typed"));
        Assert.That(made?.Grasshopper!.Inputs.Single(i => i.Name == "Height").Editable, Is.EqualTo("object"));
        Assert.That(made!.Grasshopper!.Outputs.Single().Shown, Is.True);
    }

    private const string MadeDoor = "Made door";

    /// <summary>A door style of the box with a line beside it that is ticked for plan only, and one door of it in a wall. Not run yet.</summary>
    private Guid DoorWithSymbol(bool boxInPlan = true)
    {
        GhStyle style = OnRhino.Get(() => GhReader.Read("symbol.gh", BoxFile("symbol.gh", symbol: true)));
        style = style with
        {
            Inputs = [style.Inputs[0] with { Editable = "style" }, style.Inputs[1] with { Editable = "object" }],
            Outputs = [new GhOutput("Volume", true)],
            Pieces = [.. style.Pieces.Select(p => p.Name == "Symbol" ? p with { Model = false, Preview = false } : p with { Plan = boxInPlan })],
        };
        GhTrust.Grant(style);
        DoorStyle basis = (DoorStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Door).First());
        Edit(Edits.AddStyle(basis with { Name = MadeDoor, Grasshopper = style }, ObjectKind.Door));
        Wall(0, 0, 6, 0);
        return Make($"_-Door _Style=\"{MadeDoor}\" 2,0 2,1 _Enter", ObjectKind.Door);
    }

    [Test]
    public void TheWizardOfADoorStyleHasPlanTicksAndTheChoiceOfTheHole()
    {
        string path = File("hosted.gh");
        System.IO.File.WriteAllBytes(path, BoxFile("hosted.gh", symbol: true));
        OnRhino.Do(() =>
        {
            using GhWizard wizard = new(Doc, "Door", null, [], hosted: true);
            wizard.Open(path);
            wizard.Next();
            wizard.SetName(MadeDoor);
            wizard.Next();
            wizard.SetPiece("Symbol", false, true, true);
            Assert.That(wizard.Chosen!.Pieces.Single(p => p.Name == "Symbol") is { Model: false, Plan: true }, "a part for plan only");
            Assert.That(wizard.Chosen!.Hole, Is.Null, "Auto is the start");
            Assert.That(wizard.Chosen!.Outputs.Single().Shown, Is.True, "a number of a door shows in its Properties");
            wizard.SetHole("Symbol");
            Assert.That(wizard.Chosen!.HoleOutput, Is.EqualTo("Symbol"));
            Assert.That(wizard.Chosen!.Parts.Select(p => p.Name), Is.EqualTo(new[] { "Box" }), "what is chosen as the hole is no part");
            wizard.SetHole("Volume");
            Assert.That(wizard.Chosen!.HoleOutput, Is.EqualTo("Volume"), "every output is offered");
            wizard.SetHole(null);
            wizard.Next();
            wizard.Next();
            Assert.That(wizard.Chosen!.Hole, Is.Null);
        });
    }

    [Test]
    public void ThePropertiesOfADoorOfTheStyleShowItsInputsAndNoSizeThatWouldDoNothing()
    {
        Guid door = DoorWithSymbol();
        Guid plain = Make($"_-Door {DoorSize} 4,0 4,1 _Enter", ObjectKind.Door);
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Door);
            page.Show(Doc, [door]);
            Assert.That(page.GhValues!.Rows.Select(r => (r.Name, r.IsReadOnly)), Is.EqualTo(new[] { ("Height", false), ("Volume", true) }));
            Assert.That(page.GhValues.Rows[1].Text, Does.Match(@"^\d+\.\d{3} \S+$"), "a number with the unit");
            Assert.That(new[] { "profile", "width", "height" }.Select(k => page.Settings.Control(k).Visible), Has.All.False);
            Assert.That(page.Settings.Control("elevation").Visible);
            page.Show(Doc, [plain]);
            Assert.That(page.Settings.Control("width").Visible, "a door of another style has its width");
        });
    }

    [Test]
    public void TheStyleWindowOfDoorsShowsTheInputsOfTheStyleInPlaceOfSizes()
    {
        DoorWithSymbol();
        InWindow(ObjectKind.Door, draft => new DoorsDialog(Doc, draft), (window, draft) =>
        {
            window.Select(MadeDoor);
            Assert.That(window.StyleInputs.Keys, Is.EqualTo(new[] { "Width" }));
            Assert.That(window.Values.Select(v => v.Label), Has.None.EqualTo("Size").And.None.EqualTo("Width").And.None.EqualTo("Frame width"));
            Assert.That(window.Values.Select(v => v.Label), Has.None.StartsWith("Goes into"), "no page for hosts");
            Assert.That(window.Message, Does.Contain("symbol.gh"));
            window.Select(draft.Styles[0].Name);
            Assert.That(window.Values.Select(v => v.Label), Does.Contain("Size").And.Contain("Frame width"));
            Assert.That(window.StyleInputs, Is.Empty);
        });
    }

    [Test]
    public void APartForPlanOnlyShowsAndIsPickedInFloorPlansOnly()
    {
        Guid door = DoorWithSymbol();
        // From the right the line for plans is clear of the box and the wall, which a view from above and in front is not.
        foreach ((string name, bool isPlan) in new[] { ("Right", false), ("Top", true) })
        {
            RhinoView view = OnRhino.Get(() =>
            {
                RhinoView shown = Doc.Views.First(v => v.ActiveViewport.Name.StartsWith(name, StringComparison.Ordinal));
                Doc.Views.ActiveView = shown;
                shown.Maximized = true;
                shown.ActiveViewport.ZoomBoundingBox(new BoundingBox(0, -2, 0, 6, 2, 3));
                shown.Redraw();
                return shown;
            });
            Point3d onSymbol = OnRhino.Get(() =>
            {
                InstanceObject block = (InstanceObject)Doc.Objects.FindId(door);
                Point3d at = new(0, 1, 0);
                at.Transform(block.InstanceXform);
                Assert.That(PlanOnlyParts.LeavesOut(block, view.ActiveViewport), Is.EqualTo(!isPlan), name);
                return at;
            });
            OnRhino.Do(() => Doc.Objects.UnselectAll());
            System.Drawing.Point place = MouseMessages.Pixel(view, onSymbol);
            MouseMessages.Drag(view, place, place, 0);
            Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray()), Is.EqualTo(isPlan ? new[] { door } : []), name);
        }
    }

    [Test]
    public void AClosedFlatCurveChosenAsTheHoleCutsTheWallInItsOwnShape()
    {
        GhStyle style = OnRhino.Get(() => GhReader.Read("pointed.gh", BoxFile("pointed.gh", profile: true))).ForHosted();
        style = style with { Hole = new System.Text.Json.Nodes.JsonObject { ["output"] = "Profile" } };
        GhTrust.Grant(style);
        DoorStyle basis = (DoorStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Door).First());
        Edit(Edits.AddStyle(basis with { Name = MadeDoor, Grasshopper = style }, ObjectKind.Door));
        Guid wall = Wall(0, 0, 6, 0);
        double whole = Volume(wall);
        Make($"_-Door _Style=\"{MadeDoor}\" 2,0 2,1 _Enter", ObjectKind.Door);
        // The wall is 0.3 thick and the triangle has one square metre: a box would take twice as much.
        Assert.That(whole - Volume(wall), Is.EqualTo(0.3).Within(1e-4));
    }

    [Test]
    public void APartNotTickedForPlanIsLeftOutOfFloorPlansOnly()
    {
        Guid door = DoorWithSymbol(boxInPlan: false);
        OnRhino.Do(() =>
        {
            InstanceObject block = (InstanceObject)Doc.Objects.FindId(door);
            RhinoViewport View(string name) => Doc.Views.First(v => v.ActiveViewport.Name.StartsWith(name, StringComparison.Ordinal)).ActiveViewport;
            RhinoObject[] plan = [.. PlanOnlyParts.Visible(block, View("Top"))];
            RhinoObject[] model = [.. PlanOnlyParts.Visible(block, View("Perspective"))];
            // The edges of the hole are lines of the door too, and show in both.
            static bool IsSymbol(RhinoObject p) => p.Attributes.GetUserString(PlanOnlyParts.Key) == "1";
            Assert.That((plan.Count(IsSymbol), plan.Count(p => p.Geometry is Brep)), Is.EqualTo((1, 0)), "the symbol and no box");
            Assert.That((model.Count(IsSymbol), model.Count(p => p.Geometry is Brep)), Is.EqualTo((0, 1)), "the box and no symbol");
        });
    }
}
