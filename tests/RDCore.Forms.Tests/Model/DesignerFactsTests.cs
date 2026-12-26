using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// What a visual designer asks of the model: each property's editor and choices, each class's default event, and what a container is offered.
[TestClass]
public sealed class DesignerFactsTests
{
    private static readonly PropertyDefinition[] Definitions =
        [.. typeof(P).GetFields().Select(field => field.GetValue(null)).OfType<PropertyDefinition>()];

    [TestMethod]
    [DataRow(nameof(P.Caption), PropertyEditor.Text)]
    [DataRow(nameof(P.Shortcut), PropertyEditor.Text)]
    [DataRow(nameof(P.TabIndex), PropertyEditor.Number)]
    [DataRow(nameof(P.MaxLength), PropertyEditor.Number)]
    [DataRow(nameof(P.Left), PropertyEditor.Number)]
    [DataRow(nameof(P.ScaleMode), PropertyEditor.Choice)]
    [DataRow(nameof(P.Enabled), PropertyEditor.Choice)]
    [DataRow(nameof(P.TriStateValue), PropertyEditor.Choice)]
    [DataRow(nameof(P.BackColor), PropertyEditor.Color)]
    [DataRow(nameof(P.Font), PropertyEditor.Font)]
    [DataRow(nameof(P.Picture), PropertyEditor.Picture)]
    [DataRow(nameof(P.Items), PropertyEditor.Items)]
    [DataRow(nameof(P.StatusBarItems), PropertyEditor.Items)]
    [DataRow(nameof(P.TreeItems), PropertyEditor.Items)]
    [DataRow(nameof(P.ListImages), PropertyEditor.Items)]
    [DataRow(nameof(P.Columns), PropertyEditor.Items)]
    [DataRow(nameof(P.Tabs), PropertyEditor.Items)]
    public void TheEditor_ComesFromTheValueType(string field, PropertyEditor editor) =>
        Assert.AreEqual(editor, ((PropertyDefinition)typeof(P).GetField(field)!.GetValue(null)!).Editor);

    // A definition of a value type that no editor is named for throws here.
    [TestMethod]
    public void EveryDefinition_HasAnEditor_AndChoicesWhereItIsAChoiceOrAColour()
    {
        Assert.IsNotEmpty(Definitions);
        foreach (var property in Definitions)
        {
            var hasChoices = property.Editor is PropertyEditor.Choice or PropertyEditor.Color;

            Assert.AreEqual(hasChoices, property.Choices.Count > 0, $"{property.Name} ({property.ValueType})");
        }
    }

    [TestMethod]
    public void ABooleansChoices_AreTrueAndFalse_AndNullWhereItCanBeNull()
    {
        CollectionAssert.AreEqual(new[] { "True", "False" }, P.Enabled.Choices.ToArray());
        CollectionAssert.AreEqual(new[] { "True", "False", "Null" }, P.TriStateValue.Choices.ToArray());
    }

    [TestMethod]
    public void AValueType_NoEditorIsNamedFor_IsRefused() =>
        Assert.ThrowsExactly<NotSupportedException>(() => new PropertyDefinition<long>("Big", PropertyCategory.Misc).Editor);

    // One class is enough for each definition: a document reads a property the same way on every class that has it.
    [TestMethod]
    public void EveryChoice_IsReadFromADocument()
    {
        var properties = ComponentClasses.All.SelectMany(owner => owner.Properties.Select(property => (Owner: owner, Property: property)))
            .Where(pair => !pair.Property.RunTimeOnly && pair.Property.Choices.Count > 0)
            .DistinctBy(pair => pair.Property)
            .ToArray();
        Assert.IsNotEmpty(properties);

        foreach (var (owner, property) in properties)
        {
            foreach (var choice in property.Choices)
            {
                var document = Document(owner, $"{property.Name}=\"{choice}\"");

                var read = FormXaml.Read(document);

                Assert.IsEmpty(read.Diagnostics, document);
                Assert.IsTrue(read.Form!.Find("Sample1")!.IsSet(property), document);
            }
        }
    }

    [TestMethod]
    public void TheDefaultEvents_AreTheTable()
    {
        string[] table =
        [
            "Form:Load", "MDIForm:Load", "UserControl:", "PropertyPage:",
            "CommandButton:Click", "Label:Click", "Image:Click", "PictureBox:Click", "Frame:Click", "ListBox:Click", "FileListBox:Click",
            "Menu:Click",
            "CheckBox:Changed", "OptionButton:Changed", "ToggleButton:Changed", "TextBox:Changed", "ComboBox:Changed", "ScrollBar:Changed",
            "SpinButton:Changed", "MultiPage:Changed", "TabStrip:Changed", "DriveListBox:Changed", "DirListBox:Changed", "ProgressBar:Changed",
            "DataGrid:SelectionChanged", "TreeView:SelectionChanged", "StatusBar:ItemClick", "Timer:Timer",
            "Data:", "Shape:", "Line:", "ImageList:", "CommonDialog:", "Page:",
        ];

        CollectionAssert.AreEquivalent(table, ComponentClasses.All.Select(c => $"{c.ClassName}:{c.DefaultEvent?.Name}").ToArray());
    }

    [TestMethod]
    public void ADefaultEvent_TheClassLacks_OrThatIsNotRaised_IsRefused()
    {
        var click = new EventDefinition("Click");
        var silent = new EventDefinition("Hide") { IsRaised = false };
        ComponentClass Widget(EventDefinition defaultEvent) =>
            new("Test.Widget", "Widget", ComponentKind.Control, [], [click, silent], defaultEvent: defaultEvent);

        Assert.AreSame(click, Widget(click).DefaultEvent);
        Assert.ThrowsExactly<ArgumentException>(() => Widget(new EventDefinition("Load")));
        Assert.ThrowsExactly<ArgumentException>(() => Widget(new EventDefinition("Click")));
        Assert.ThrowsExactly<ArgumentException>(() => Widget(silent));
    }

    [TestMethod]
    [DataRow("RDForms.Form")]
    [DataRow("RDForms.Frame")]
    public void TheToolbox_OfAFormOrAFrame_IsEveryControlButAPageAndTheDataControl(string container)
    {
        var expected = ComponentClasses.All
            .Where(c => c.Kind == ComponentKind.Control && c != ComponentClasses.Page && c != ComponentClasses.Data)
            .ToArray();

        var offered = ComponentClasses.AddableTo(ComponentClasses.ByTypeName(container)!).ToArray();

        CollectionAssert.AreEqual(expected, offered);
        CollectionAssert.Contains(offered, ComponentClasses.CommandButton);
    }

    [TestMethod]
    public void TheToolbox_OffersAPage_OnlyInAMultiPage()
    {
        CollectionAssert.AreEqual(new[] { ComponentClasses.Page }, ComponentClasses.AddableTo(ComponentClasses.MultiPage).ToArray());
        Assert.IsEmpty(ComponentClasses.AddableTo(ComponentClasses.TextBox));
    }

    [TestMethod]
    public void ACommandButtonsValue_IsNotReadFromADocument()
    {
        var read = FormXaml.Read(Document(ComponentClasses.CommandButton, "Value=\"True\""));

        CollectionAssert.AreEqual(new[] { FormXamlDiagnosticKind.UnknownProperty }, read.Diagnostics.Select(d => d.Kind).ToArray());
        var button = read.Form!.Find("Sample1")!;
        CollectionAssert.AreEqual(new[] { new UnmodelledProperty("Value", "True") }, button.UnmodelledProperties);
        Assert.IsFalse(button.IsSet(P.CommandButtonValue));
    }

    // A document with one component of the class, named Sample1, that has the attribute.
    internal static string Document(ComponentClass owner, string attribute)
    {
        const string Start = $"xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"1\"";
        if (owner.Kind == ComponentKind.Root)
            return $"<{owner.ClassName} {Start} Name=\"Sample1\" {attribute} />";

        var element = $"<{owner.ClassName} Name=\"Sample1\" {attribute} />";
        if (owner == ComponentClasses.Page)
            element = $"<MultiPage Name=\"Pages1\">{element}</MultiPage>";
        return $"<Form {Start} Name=\"Form1\">{element}</Form>";
    }
}
