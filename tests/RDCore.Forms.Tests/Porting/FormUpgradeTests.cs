using RDCore.Forms.Import.MSForms;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.Forms.Xaml;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Porting;

// A VB6 form that is written in the format 2026.1: the same controls at the same places, each with the values it had, said as that format says them.
[TestClass]
public sealed class FormUpgradeTests
{
    private static readonly FormFont Arial = new("Arial", 9.75, FormFont.BoldWeight, Italic: true);

    private static ComponentInstance Control(ComponentClass type, string name, double left = 0, double top = 0, double width = 80, double height = 32, int? index = null)
    {
        var control = new ComponentInstance(type, name, index);
        return type.Has(P.Left) && type.HasExtent ? control.Set(P.Left, left).Set(P.Top, top).Set(P.Width, width).Set(P.Height, height) : control;
    }

    private static ComponentInstance Holding(ComponentInstance container, params ComponentInstance[] controls)
    {
        foreach (var control in controls)
            control.SetContainer(container);
        return container;
    }

    private static FormDefinition VB6Form(params ComponentInstance[] controls) => new(Holding(
        new ComponentInstance(C.Form, "Form1") { Format = FormFormat.VB6 }.Set(P.Width, 480d).Set(P.Height, 320d), controls));

    private static string Document(FormDefinition form, PortedFormCode? code = null) =>
        FormXaml.Written(form, FormFormat.V2026_1, wholePixels: true, code);

    private static FormDefinition Ported(FormDefinition form, PortedFormCode? code = null)
    {
        var read = FormXaml.Read(Document(form, code));
        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual(FormFormat.V2026_1, read.Form!.Format);
        return read.Form;
    }

    private static string Names(IEnumerable<ComponentInstance> components) => string.Join(" ", components);

    [TestMethod]
    public void EachContainer_GoesFromItsBottomControlToItsTopOne_AndCodeStillListsTheOneOnTopFirst()
    {
        var form = VB6Form(
            Holding(Control(C.Frame, "fra"), Control(C.OptionButton, "opt", index: 0), Control(C.OptionButton, "opt", index: 1), Control(C.Label, "lblIn"), Control(C.Image, "imgIn")),
            Control(C.CommandButton, "cmd"), Control(C.Label, "lbl"), Control(C.Shape, "shp"),
            Holding(new ComponentInstance(C.Menu, "mnuFile"), new ComponentInstance(C.Menu, "mnuOpen"), new ComponentInstance(C.Menu, "mnuExit")));

        var ported = Ported(form);

        Assert.AreEqual("shp lbl cmd fra mnuFile", Names(ported.Root.Contents));
        Assert.AreEqual("imgIn lblIn opt(1) opt(0)", Names(ported.Find("fra")!.Contents));
        Assert.AreEqual(Names(form.Controls), Names(ported.Controls));
        Assert.AreEqual("fra cmd lbl shp mnuFile", Names(form.Root.Contents), "the form given stays");
    }

    [TestMethod]
    public void AMultiPagesPages_KeepTheirOrder_AndTheControlsOfAPageTurnRound()
    {
        var pages = Holding(Control(C.MultiPage, "pages"), new ComponentInstance(C.Page, "one"), Holding(new ComponentInstance(C.Page, "two"),
            Control(C.TextBox, "a"), Control(C.TextBox, "b")));

        var ported = Ported(VB6Form(pages));

        Assert.AreEqual("one two", Names(ported.Find("pages")!.Contents));
        Assert.AreEqual("b a", Names(ported.Find("two")!.Contents));
    }

    // VB6's Controls is every control in the order of the file's blocks, measured with VB6, whatever is docked and whatever has a window. The letters are
    // those of Made; b is a Label, and F a Frame that holds a Label c, then a TextBox d.
    [TestMethod]
    [DataRow("T L", "T L", DisplayName = "a toolbar, then a box at the left")]
    [DataRow("T U L R B", "T U L R B")]
    [DataRow("T x L", "T x L")]
    [DataRow("b x", "b x", DisplayName = "a Label, then a TextBox")]
    [DataRow("x F b", "x F c d b", DisplayName = "a Label before a TextBox, in a Frame")]
    public void Controls_IsInTheFilesOrder(string file, string expected)
    {
        var form = VB6Form([.. file.Split(' ').Select(Made)]);

        var ported = Ported(form);

        Assert.AreEqual(expected, Names(form.Controls));
        Assert.AreEqual(expected, Names(ported.Controls));
    }

    [TestMethod]
    public void OnlyAFormWhoseControlsWouldGoInAnotherOrder_NumbersThem()
    {
        Assert.DoesNotContain("ControlsIndex", Document(VB6Form(Made("L"), Made("T"), Made("x"), Made("b"))));
        Assert.Contains("ControlsIndex", Document(VB6Form(Made("T"), Made("L"))));
    }

    private static ComponentInstance Box(string name, Align align, double left, double top, double width, double height) =>
        Control(C.PictureBox, name, left, top, width, height).Set(P.Align, align);

    private static (double, double, double, double) PlaceOf(FormDefinition form, string name)
    {
        FormLayout.Of(form);
        var control = form.Find(name)!;
        return (control.Get(P.Left), control.Get(P.Top), control.Get(P.Width), control.Get(P.Height));
    }

    private static ComponentInstance Made(string name) => name switch
    {
        "T" => Box(name, Align.Top, 0, 0, 480, 40),
        "U" => Box(name, Align.Top, 0, 0, 480, 30),
        "B" => Box(name, Align.Bottom, 0, 0, 480, 40),
        "L" => Box(name, Align.Left, 0, 0, 100, 320),
        "R" => Box(name, Align.Right, 0, 0, 100, 320),
        "b" => Control(C.Label, name, 200, 200),
        "F" => Holding(Control(C.Frame, name, 150, 100, 200, 120), Control(C.Label, "c"), Control(C.TextBox, "d")),
        "x" => Control(C.TextBox, name, 20, 150),
        "y" => Control(C.TextBox, name, 200, 10, 80, 20),
        _ => Control(C.TextBox, name, 20, 10, 80, 100),
    };

    // VB6 docks the boxes at the top and the bottom outside the others, whenever code aligns them.
    [TestMethod]
    public void ABoxThatCodeAlignsToTheTop_IsOutsideTheOneOnTheLeft_AsInVB6()
    {
        var top = Box("picTop", Align.None, 120, 100, 200, 40);
        var form = VB6Form(Box("picSide", Align.Left, 0, 0, 100, 320), top);

        var ported = Ported(form, new PortedFormCode { AlignedControls = [top] });
        FormLayout.Of(ported);
        ported.Find("picTop")!.Set(P.Dock, DockSide.Top);

        Assert.AreEqual((0d, 0d, 480d, 40d), PlaceOf(ported, "picTop"));
        Assert.AreEqual((0d, 40d, 100d, 280d), PlaceOf(ported, "picSide"));
    }

    [TestMethod]
    public void ABoxInAFrame_IsNotDocked_AndAStatusBarThereNeither()
    {
        var bar = Control(C.StatusBar, "bar", 8, 60, 100, 24);
        var form = VB6Form(Holding(Control(C.Frame, "fra", 20, 20, 200, 120), Box("pic", Align.Top, 30, 24, 50, 20), bar));

        var ported = Ported(form);

        Assert.AreEqual((30d, 24d, 50d, 20d), PlaceOf(ported, "pic"));
        Assert.AreEqual((8d, 60d, 100d, 24d), PlaceOf(ported, "bar"));
    }

    // A port leaves a place of 0 out, and in the format 2026.1 a place left out is below the caption, or beside the docked box.
    [TestMethod]
    public void AControlInTheCorner_OfAFrameOrUnderADockedBox_StaysThere()
    {
        var (inFrame, behind) = (new ComponentInstance(C.TextBox, "inFrame").Set(P.Width, 80d).Set(P.Height, 24d), new ComponentInstance(C.TextBox, "behind").Set(P.Width, 80d).Set(P.Height, 24d));

        var ported = Ported(VB6Form(Holding(Control(C.Frame, "fra", 120, 60, 200, 120), inFrame), Box("picSide", Align.Left, 0, 0, 100, 320), behind));

        Assert.AreEqual((0d, 0d, 80d, 24d), PlaceOf(ported, "behind"));
        Assert.IsTrue(ported.Find("inFrame")!.IsSet(P.Left) && ported.Find("inFrame")!.IsSet(P.Top));
    }

    [TestMethod]
    public void AControlUnderAToolbar_KeepsItsTop()
    {
        var ported = Ported(VB6Form(Box("picToolbar", Align.Top, 0, 0, 480, 40), Control(C.TextBox, "Text1", 8, 48, 100, 24)));

        Assert.AreEqual(DockSide.Top, ported.Find("picToolbar")!.Get(P.Dock));
        Assert.AreEqual((8d, 48d, 100d, 24d), PlaceOf(ported, "Text1"));
    }

    // Each letter is a control of the file, the one on top first: T and U are docked to the top, B to the bottom, L and R to the sides, x is over the left box
    // alone, y over the top one alone, and z over both.
    [TestMethod]
    [DataRow("T U L R B", "B U T R L")]
    [DataRow("L T", "T L")]
    [DataRow("T L", "T L")]
    [DataRow("T x L", "T L x", DisplayName = "a control over the left box stays over it")]
    [DataRow("L x T", "T x L", DisplayName = "a control under the left box stays under it")]
    [DataRow("y T L", "T L y")]
    [DataRow("T y L", "y T L", DisplayName = "a control under the top box stays under it")]
    [DataRow("T z L", "T L z", DisplayName = "one that is over one box and under the other: the boxes dock as in VB6")]
    public void DockedBoxes_AreInTheOrderTheyDockIn_AndEachOtherControlStaysOverOrUnderThem(string file, string expected)
    {
        var form = VB6Form([.. file.Split(' ').Select(Made)]);
        var copy = form.Copy();
        AlignLayout.Of(copy);

        var ported = Ported(form);

        Assert.AreEqual(expected, Names(ported.Root.Contents));
        foreach (var box in copy.Root.Contents)
            Assert.AreEqual((box.Get(P.Left), box.Get(P.Top), box.Get(P.Width), box.Get(P.Height)), PlaceOf(ported, box.Name), box.Name);
    }

    // What a control inherits depends on its class and on each container around it: every class that has a container, in a form and a Frame that set everything.
    [TestMethod]
    public void EachControl_HasTheValuesItHad_AndSetsNoneThatItsContainerGivesIt()
    {
        PropertyDefinition[] inheritable = [P.Font, P.BackColor, P.ForeColor, P.RightToLeft];
        var red = FormColor.FromRgb(255, 0, 0);
        var wrong = new List<string>();
        foreach (var type in C.All.Where(type => type.Kind == ComponentKind.Control && C.CanHold(C.Frame, type) && !C.IsPanel(type)))
        {
            ComponentInstance Dressed(ComponentInstance component)
            {
                foreach (var (property, value) in new (PropertyDefinition, object)[] { (P.Font, Arial), (P.BackColor, red), (P.ForeColor, red), (P.RightToLeft, true) })
                    component.TrySet(property, value);
                return component;
            }

            var form = VB6Form(Dressed(Holding(Control(C.Frame, "fra"), Control(type, "plain"), Dressed(Control(type, "dressed")))));
            Dressed(form.Root);
            var ported = Ported(form);
            foreach (var name in new[] { "fra", "plain", "dressed" })
            {
                var (before, after) = (form.Find(name)!, ported.Find(name)!);
                foreach (var property in inheritable.Where(type.Has).Where(before.Class.Has))
                {
                    if (!Equals(before.GetBoxed(property), after.GetBoxed(property)))
                        wrong.Add($"{type.ClassName} {name}.{property.Name}: {after.GetBoxed(property)}");
                    // A Form has no RightToLeft, and neither has a Frame.
                    if (name != "plain" && after.IsSet(property) && InheritedProperties.IsInherited(after.Class, property) && ported.Root.Class.Has(property))
                        wrong.Add($"{type.ClassName} {name}.{property.Name} is set");
                }
            }
        }

        Assert.AreEqual("", string.Join("\n", wrong));
    }

    [TestMethod]
    public void AFont_SaysThePartsThatDifferFromItsContainers()
    {
        var form = VB6Form(Control(C.Label, "same").Set(P.Font, Arial), Control(C.Label, "light").Set(P.Font, Arial with { Weight = FormFont.NormalWeight }),
            Control(C.Label, "large").Set(P.Font, Arial with { Size = 24 }), Control(C.Label, "named").Set(P.Font, Arial with { Name = "MS Sans Serif" }));
        form.Root.Set(P.Font, Arial);

        var ported = Ported(form);

        Assert.AreEqual(FormFontParts.All, ported.Find("same")!.InheritedParts(P.Font));
        Assert.AreEqual(FormFontParts.All & ~FormFontParts.Weight, ported.Find("light")!.InheritedParts(P.Font));
        Assert.AreEqual(FormFontParts.All & ~FormFontParts.Size, ported.Find("large")!.InheritedParts(P.Font));
        foreach (var label in form.Root.Contents)
            Assert.AreEqual(label.Get(P.Font), ported.Find(label.Name)!.Get(P.Font), label.Name);
    }

    // Code that changes a container changed it alone: what would follow it has its own value, and what has one, or has it from a container between, doesn't
    // say it again.
    [TestMethod]
    public void AControlThatWouldFollowACodesChange_SaysItsOwnValue()
    {
        var form = VB6Form(Control(C.Label, "lbl"), Control(C.TextBox, "txt"), Holding(Control(C.Frame, "fra"), Control(C.Label, "lblIn")));
        var code = new PortedFormCode { AssignedProperties = [(form.Root, P.BackColor), (form.Root, P.Font), (form.Root, P.Caption)] };

        var ported = Ported(form, code);
        var before = ported.Root.Descendants().Select(c => (c, c.Get(P.BackColor), c.Get(P.Font))).ToList();
        ported.Root.Set(P.BackColor, FormColor.FromRgb(255, 0, 0)).Set(P.Font, Arial);

        foreach (var (control, color, font) in before)
            Assert.AreEqual((color, font), (control.Get(P.BackColor), control.Get(P.Font)), control.Name);
        Assert.IsFalse(ported.Find("lblIn")!.IsSet(P.BackColor));
        Assert.IsFalse(Ported(form).Find("lbl")!.IsSet(P.BackColor));
    }

    [TestMethod]
    public void CodeOfAnotherForm_IsRefused()
    {
        var code = new PortedFormCode { AlignedControls = [Box("pic", Align.None, 0, 0, 8, 8)] };

        Assert.ThrowsExactly<ArgumentException>(() => FormXaml.WritePorted(VB6Form(), code));
    }

    [TestMethod]
    [DataRow("", "", "")]
    [DataRow("cmdOK", "", "cmdOK")]
    [DataRow("cmdOK cmd(1)", "", "cmdOK", DisplayName = "two: the file's first")]
    [DataRow("cmd(1)", "cmdOK", "cmd(1)")]
    public void TheForm_NamesItsDefaultAndItsCancelButton(string isDefault, string isCancel, string expected)
    {
        ComponentInstance[] buttons = [Control(C.CommandButton, "cmdOK"), Control(C.CommandButton, "cmd", index: 0), Control(C.CommandButton, "cmd", index: 1)];
        foreach (var button in buttons)
            button.Set(P.Default, isDefault.Split(' ').Contains(button.ToString())).Set(P.Cancel, button.ToString() == isCancel);

        var ported = Ported(VB6Form(buttons[0], Holding(Control(C.Frame, "fra"), buttons[1], buttons[2])));

        Assert.AreEqual(expected, ported.Root.Get(P.DefaultButtonName));
        Assert.AreEqual(isCancel, ported.Root.Get(P.CancelButtonName));
    }

    [TestMethod]
    public void ASizeThatTheFileDoesNotSay_IsStillNone()
    {
        var ported = Ported(VB6Form(new ComponentInstance(C.CommandButton, "cmd").Set(P.Width, 40d)));

        Assert.AreEqual((40d, 0d), (ported.Find("cmd")!.Get(P.Width), ported.Find("cmd")!.Get(P.Height)));
    }

    [TestMethod]
    [DataRow(8.5, 8d)]
    [DataRow(66.67, 67d)]
    [DataRow(-0.5, -1d)]
    public void APlace_IsInWholePixels_AndASizeAboveZeroIsAtLeastOne(double left, double expected)
    {
        var button = Ported(VB6Form(Control(C.CommandButton, "cmd", left, width: 0.4))).Find("cmd")!;

        Assert.AreEqual((expected, 1d), (button.Get(P.Left), button.Get(P.Width)));
    }

    [TestMethod]
    public void ACaptionThatStartsWithABrace_IsRead()
    {
        var ported = Ported(VB6Form(Control(C.Label, "lbl").Set(P.Caption, "{Binding}")));

        Assert.AreEqual("{Binding}", ported.Find("lbl")!.Get(P.Caption));
    }

    // k1 and k2 are of a class the form has not: the file has them between a and b.
    [TestMethod]
    public void AControlKeptAsText_StaysBetweenTheSameControls()
    {
        var form = VB6Form(Control(C.TextBox, "a"), Control(C.TextBox, "b"));
        form.Root.UnmodelledContents.AddRange([new("Lib.X", "k1", 1, ""), new("Lib.X", "k2", 1, ""), new("Lib.X", "last", 2, "")]);

        var document = Document(form);

        string[] names = ["last", "b", "k2", "k1", "a"];
        var places = names.Select(name => document.IndexOf($"Name=\"{name}\"", StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, places);
        CollectionAssert.AreEqual(places.Order().ToList(), places);
    }
}
