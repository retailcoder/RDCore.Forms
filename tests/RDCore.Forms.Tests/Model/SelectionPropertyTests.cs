using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// SelStart, SelLength and SelText, which only a running program sets: on the component, as the runtime's host reads and sets them.
[TestClass]
public sealed class SelectionPropertyTests
{
    private static ComponentInstance Box(string text)
    {
        var box = new ComponentInstance(ComponentClasses.TextBox, "Text1");
        box.Let(P.TextValue, text);
        return box;
    }

    private static ComponentInstance Combo(DropDownStyle style) => new ComponentInstance(ComponentClasses.ComboBox, "Combo1").Set(P.DropDownStyle, style);

    [TestMethod]
    public void TheRunTimeOnlyProperties_AreTheSelections() =>
        CollectionAssert.AreEqual(
            new[] { "ComboBox.SelLength", "ComboBox.SelStart", "ComboBox.SelText", "TextBox.SelLength", "TextBox.SelStart", "TextBox.SelText" },
            ComponentClasses.All.SelectMany(c => c.Properties.Where(p => p.RunTimeOnly).Select(p => $"{c.ClassName}.{p.Name}")).Order().ToArray());

    // A run-time-only property is neither read-only nor unavailable: the host lets a program read and set it.
    [TestMethod]
    public void ASelection_IsReadAndSetAtRunTime()
    {
        foreach (var property in new PropertyDefinition[] { P.SelStart, P.SelLength, P.SelText })
        {
            Assert.IsFalse(ComponentClasses.TextBox.IsReadOnlyAtRunTime(property), property.Name);
            Assert.IsFalse(ComponentClasses.ComboBox.IsNotAvailableAtRunTime(property), property.Name);
        }
    }

    [TestMethod]
    public void ADropdownList_HasNoSelection_ToReadOrSet()
    {
        var list = Combo(DropDownStyle.DropdownList);
        var combo = Combo(DropDownStyle.DropdownCombo);

        Assert.IsFalse(list.TryGet(P.SelStart, out _));
        Assert.IsFalse(list.TrySet(P.SelLength, 0));
        Assert.IsFalse(list.TrySet(P.SelText, ""));
        Assert.IsTrue(combo.TryGet(P.SelText, out var text));
        Assert.AreEqual("", text);
        Assert.IsTrue(combo.TrySet(P.SelStart, 0));
    }

    // Each step's text, selection and caret are stored before any of their PropertyChanged: a view's Changed, raised from the text,
    // reads the caret after what the step inserted.
    [TestMethod]
    public void ASelTextStep_IsStoredWhole_BeforeItsChangesAreRaised()
    {
        var box = Box("Hello world");
        box.Let(P.SelStart, 2);
        box.Let(P.SelLength, 3);
        var raised = new List<string>();
        box.PropertyChanged += (_, e) =>
            raised.Add($"{e.Property.Name} by {e.AssignedProperty.Name}: {box.Get(P.TextValue)}@{box.Get(P.SelStart)}+{box.Get(P.SelLength)}");

        box.Let(P.SelText, "XY");

        CollectionAssert.AreEqual(new[]
        {
            "Value by SelText: HeXY world@4+0", "SelStart by SelText: HeXY world@4+0", "SelLength by SelText: HeXY world@4+0",
        }, raised);
    }

    [TestMethod]
    public void ATextFromCode_SelectsNothing_AndTheSameTextKeepsTheSelection()
    {
        var box = Box("Hello world");
        box.Let(P.SelStart, 2);
        box.Let(P.SelLength, 3);
        var raised = new List<string>();
        box.PropertyChanged += (_, e) => raised.Add($"{e.Property.Name} by {e.AssignedProperty.Name}");

        box.Let(P.TextValue, "Hello world");
        var kept = (box.Get(P.SelStart), box.Get(P.SelLength));
        box.Let(P.TextValue, "abc");

        Assert.AreEqual((2, 3), kept);
        Assert.AreEqual((0, 0), (box.Get(P.SelStart), box.Get(P.SelLength)));
        CollectionAssert.AreEqual(new[] { "Value by Value", "Value by Value", "SelStart by Value", "SelLength by Value" }, raised);
    }

    // A TextBox's text is its Value and a ComboBox's its Text: each rule reads and writes the one the class has.
    [TestMethod]
    [DataRow("RDForms.TextBox", "Value")]
    [DataRow("RDForms.ComboBox", "Text")]
    public void TheSelectionRules_UseTheTextOfTheControlsClass(string typeName, string textName)
    {
        var type = ComponentClasses.ByTypeName(typeName)!;
        var property = (PropertyDefinition<string>)type.Property(textName)!;
        var box = new ComponentInstance(type, "Control1");
        box.Let(property, "Hello");

        box.Let(P.SelStart, 9);
        var start = box.Get(P.SelStart);
        box.Let(P.SelStart, 1);
        box.Let(P.SelLength, 9);
        var (length, selected) = (box.Get(P.SelLength), box.Get(P.SelText));
        box.Let(P.SelText, "i");
        var replaced = (box.Get(property), box.Get(P.SelStart));
        box.Let(property, "x");

        Assert.AreEqual((5, 4, "ello"), (start, length, selected));
        Assert.AreEqual(("Hi", 2), replaced);
        Assert.AreEqual(0, box.Get(P.SelStart));
    }

    [TestMethod]
    public void ANullSelText_IsRefused() => Assert.ThrowsExactly<ArgumentNullException>(() => Box("abc").TrySet(P.SelText, null));

    // A designer's reset of the text leaves no selection past its end to read.
    [TestMethod]
    public void ASelection_IsReadWithinTheText()
    {
        var box = Box("Hello world");
        box.Let(P.SelStart, 6);
        box.Let(P.SelLength, 5);

        box.Reset(P.TextValue);

        Assert.AreEqual("", box.Get(P.SelText));
    }

    [TestMethod]
    public void AFormsFile_HoldsNoSelection()
    {
        var box = Box("Hello world");
        box.Let(P.SelStart, 2);
        var form = new FormDefinition(new ComponentInstance(ComponentClasses.Form, "Form1"));
        box.SetContainer(form.Root);

        var written = FormXaml.Write(form);
        var read = FormXaml.Read(written.Replace("Name=\"Text1\"", "Name=\"Text1\" SelLength=\"4\"", StringComparison.Ordinal));
        var text1 = read.Form!.Find("Text1")!;

        Assert.DoesNotContain("SelStart", written);
        Assert.AreEqual(FormXamlDiagnosticKind.UnknownProperty, read.Diagnostics.Single().Kind);
        Assert.IsFalse(text1.IsSet(P.SelLength));
        Assert.AreEqual(new UnmodelledProperty("SelLength", "4"), text1.UnmodelledProperties.Single());
    }

    [TestMethod]
    public void AVB6File_HoldsNoSelection()
    {
        var import = VB6FormReader.Read(string.Join("\r\n",
            "VERSION 5.00",
            "Begin VB.Form Form1 ",
            "   ClientHeight    =   3000",
            "   ClientWidth     =   4000",
            "   Begin VB.TextBox Text1 ",
            "      SelStart        =   3",
            "      Text            =   \"Hello\"",
            "   End",
            "End",
            "Attribute VB_Name = \"Form1\"",
            ""));
        var text1 = import.Form!.Find("Text1")!;

        Assert.IsEmpty(import.Diagnostics);
        Assert.IsFalse(text1.IsSet(P.SelStart));
        Assert.AreEqual(new UnmodelledProperty("SelStart", "3"), text1.UnmodelledProperties.Single());
    }
}
