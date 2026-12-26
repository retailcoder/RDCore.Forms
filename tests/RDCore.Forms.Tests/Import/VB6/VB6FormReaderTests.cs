using System.Globalization;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;

namespace RDCore.Forms.Tests.Import.VB6;

[TestClass]
public sealed class VB6FormReaderTests
{
    private static string Form(params string[] contents) =>
        string.Join("\r\n", [
            "VERSION 5.00",
            "Begin VB.Form Form1 ",
            "   Caption         =   \"Form1\"",
            "   ClientHeight    =   3000",
            "   ClientWidth     =   4000",
            .. contents,
            "End",
            "Attribute VB_Name = \"Form1\"",
            ""]);

    private static string[] Label(params string[] properties) =>
        ["   Begin VB.Label Label1 ", .. properties.Select(p => "      " + p), "   End"];

    private static byte[] Bytes(params int[] bytes) => bytes.Select(b => (byte)b).ToArray();

    [TestMethod]
    public void AFileWithNoBeginBlock_HoldsNoForm()
    {
        var import = VB6FormReader.Read("Attribute VB_Name = \"Module1\"\r\nOption Explicit\r\n");

        Assert.IsNull(import.Form);
        Assert.AreEqual(VB6ImportSeverity.Error, import.Diagnostics.Single(d => d.Kind == VB6ImportDiagnosticKind.NoDesignerBlock).Severity);
    }

    [TestMethod]
    public void ARootThatIsNoForm_HoldsNoForm()
    {
        var import = VB6FormReader.Read("VERSION 5.00\r\nBegin VB.CommandButton Command1 \r\nEnd\r\n");

        Assert.IsNull(import.Form);
        Assert.AreEqual(VB6ImportDiagnosticKind.NotAFormRoot, import.Diagnostics.Single().Kind);
        Assert.AreEqual(2, import.Diagnostics.Single().Line);
        Assert.AreEqual(new UnmodelledComponent("VB.CommandButton", "Command1", 0, "Begin VB.CommandButton Command1 \r\nEnd"), import.UnmodelledRoot);
    }

    // the classes of VB6's VB library port to RDForms': VB.Form is RDForms.Form, VB.Label is RDForms.Label. A class an RDForms
    // document names is no VB6 class.
    [TestMethod]
    public void AVBClass_IsReadAsTheRDFormsClassItPortsTo()
    {
        var import = VB6FormReader.Read(Form([.. Label(), "   Begin RDForms.Label Label2 ", "   End"]));

        Assert.AreSame(ComponentClasses.Form, import.Form!.Root.Class);
        Assert.AreEqual("RDForms.Label", import.Form.Find("Label1")!.Class.TypeName);
        Assert.IsNull(import.Form.Find("Label2"));
        Assert.AreEqual(VB6ImportDiagnosticKind.UnmodelledClass, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    [DataRow("Label", DisplayName = "a control")]
    [DataRow("Form", DisplayName = "a root")]
    public void AClassWithoutItsLibrary_IsKeptAsText(string typeName)
    {
        var block = $"Begin {typeName} Thing1 \r\nEnd";
        var asRoot = VB6FormReader.Read($"VERSION 5.00\r\n{block}\r\n");
        var inAForm = VB6FormReader.Read(Form($"   Begin {typeName} Thing1 ", "   End")).Form!;

        Assert.IsNull(asRoot.Form);
        Assert.AreEqual(new UnmodelledComponent(typeName, "Thing1", 0, block), asRoot.UnmodelledRoot);
        Assert.IsNull(inAForm.Find("Thing1"));
        Assert.AreEqual(typeName, inAForm.Root.UnmodelledContents.Single().TypeName);
    }

    [TestMethod]
    public void PropertyAndClassNames_AreReadWithoutRegardToCase()
    {
        var import = VB6FormReader.Read(Form("   begin vb.label Label1 ", "      CAPTION = \"x\"", "   End"));

        Assert.AreEqual("x", import.Form!.Find("Label1")!.Get(Properties.Caption));
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    public void AButtonsStyleAndItsDownAndDisabledPictures_AreRead()
    {
        // One picture record: its length, the picture signature, the image's length, then the image.
        var companion = Bytes(10, 0, 0, 0, 0x6C, 0x74, 0, 0, 2, 0, 0, 0, 0x42, 0x4D);
        var import = VB6FormReader.Read(Form(
            "   Begin VB.CommandButton Command1 ",
            "      DisabledPicture =   \"Form1.frx\":0000",
            "      DownPicture     =   \"Form1.frx\":0000",
            "      Style           =   1  'Graphical",
            "   End",
            "   Begin VB.CheckBox Check1 ",
            "      Style           =   1  'Graphical",
            "   End",
            "   Begin VB.OptionButton Option1 ",
            "      Style           =   1  'Graphical",
            "   End"), companion);
        var button = import.Form!.Find("Command1")!;

        Assert.AreEqual(ButtonStyle.Graphical, button.Get(Properties.ButtonStyle));
        CollectionAssert.AreEqual(Bytes(0x42, 0x4D), button.Get(Properties.DownPicture));
        CollectionAssert.AreEqual(Bytes(0x42, 0x4D), button.Get(Properties.DisabledPicture));
        Assert.AreEqual(ButtonStyle.Graphical, import.Form.Find("Check1")!.Get(Properties.ButtonStyle));
        Assert.AreEqual(ButtonStyle.Graphical, import.Form.Find("Option1")!.Get(Properties.ButtonStyle));
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    [DataRow("0", false)]
    [DataRow("1", true)]
    public void AListBoxsStyle_IsReadAsItsCheckBoxes(string style, bool expected)
    {
        var import = VB6FormReader.Read(Form("   Begin VB.ListBox List1 ", "      Style           =   " + style, "   End"));

        Assert.AreEqual(expected, import.Form!.Find("List1")!.Get(Properties.CheckBoxes));
        Assert.IsEmpty(import.Form.Find("List1")!.UnmodelledProperties);
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    [DataRow("0", PictureSizeMode.Clip)]
    [DataRow("-1", PictureSizeMode.Stretch)]
    public void AnImagesStretch_IsReadAsItsPictureSizeMode(string stretch, PictureSizeMode expected)
    {
        var import = VB6FormReader.Read(Form("   Begin VB.Image Image1 ", "      Stretch         =   " + stretch, "   End"));

        Assert.AreEqual(expected, import.Form!.Find("Image1")!.Get(Properties.PictureSizeMode));
        Assert.IsEmpty(import.Form.Find("Image1")!.UnmodelledProperties);
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    [DataRow("0", false)]
    [DataRow("1", true)]
    public void ACheckBoxsValue_IsReadAsFalseOrTrue(string value, bool expected)
    {
        var import = VB6FormReader.Read(Form("   Begin VB.CheckBox Check1 ", "      Value           =   " + value, "   End"));

        Assert.AreEqual<bool?>(expected, import.Form!.Find("Check1")!.Get(Properties.TriStateValue));
    }

    [TestMethod]
    public void ACheckBoxsValueOf2_IsReadAsNull_AndOneOutsideZeroToTwoIsKept()
    {
        var import = VB6FormReader.Read(Form(
            "   Begin VB.CheckBox Check1 ", "      Value           =   2", "   End",
            "   Begin VB.CheckBox Check2 ", "      Value           =   3", "   End"));

        Assert.IsNull(import.Form!.Find("Check1")!.Get(Properties.TriStateValue));
        Assert.IsTrue(import.Form.Find("Check1")!.IsSet(Properties.TriStateValue));
        Assert.AreEqual<bool?>(false, import.Form.Find("Check2")!.Get(Properties.TriStateValue));
        Assert.HasCount(1, import.Form.Find("Check2")!.UnmodelledProperties);
    }

    // VB6's CommandButton has no ForeColor, and the model's has none: a file that gives it one keeps that line as text.
    [TestMethod]
    public void ACommandButtonsForeColor_IsKeptAsText()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.CommandButton Command1 ", "      ForeColor       =   &H000000FF&", "   End"));
        var button = import.Form!.Find("Command1")!;

        Assert.IsFalse(ComponentClasses.CommandButton.Has(Properties.ForeColor));
        Assert.Contains(new UnmodelledProperty("ForeColor", "&H000000FF&"), button.UnmodelledProperties);
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    [DataRow("CommandButton")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    public void AButtonsMaskColorAndUseMaskColor_AreRead(string type)
    {
        var import = VB6FormReader.Read(Form(
            $"   Begin VB.{type} Button1 ",
            "      MaskColor       =   &H00FF00FF&",
            "      Style           =   1  'Graphical",
            "      UseMaskColor    =   -1  'True",
            "   End"));
        var button = import.Form!.Find("Button1")!;

        Assert.AreEqual((FormColor.FromRgb(255, 0, 255), true), (button.Get(Properties.MaskColor), button.Get(Properties.UseMaskColor)));
        Assert.IsEmpty(button.UnmodelledProperties);
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    public void TheFileSystemLists_AreRead_AFileListBoxWithItsPatternAndItsAttributes()
    {
        var import = VB6FormReader.Read(Form(
            "   Begin VB.DriveListBox Drive1 ", "      Height          =   315", "      TabIndex        =   0", "      Width           =   2000", "   End",
            "   Begin VB.DirListBox Dir1 ", "      Height          =   1500", "      TabIndex        =   1", "      Width           =   2000", "   End",
            "   Begin VB.FileListBox File1 ", "      Height          =   1500", "      Hidden          =   -1  'True",
            "      Pattern         =   \"*.txt;*.bas\"", "      ReadOnly        =   0   'False", "      System          =   -1  'True",
            "      TabIndex        =   2", "      Width           =   2000", "   End"));
        var form = import.Form!;
        var file = form.Find("File1")!;

        Assert.IsEmpty(import.Diagnostics);
        Assert.AreSame(ComponentClasses.DriveListBox, form.Find("Drive1")!.Class);
        Assert.AreSame(ComponentClasses.DirListBox, form.Find("Dir1")!.Class);
        Assert.AreSame(ComponentClasses.FileListBox, file.Class);
        Assert.AreEqual(("*.txt;*.bas", true, false, true, true, true), (file.Get(Properties.Pattern), file.Get(Properties.Hidden),
            file.Get(Properties.ReadOnly), file.Get(Properties.SystemFiles), file.Get(Properties.Archive), file.Get(Properties.Normal)));
    }

    [TestMethod]
    public void AValueThePropertyCannotHold_IsKeptAsText_AndReported()
    {
        var import = VB6FormReader.Read(Form(Label("Alignment       =   7")));
        var label = import.Form!.Find("Label1")!;

        Assert.IsFalse(label.IsSet(Properties.Alignment));
        Assert.Contains(new UnmodelledProperty("Alignment", "7"), label.UnmodelledProperties);
        var diagnostic = import.Diagnostics.Single();
        Assert.AreEqual((VB6ImportDiagnosticKind.InvalidValue, 7), (diagnostic.Kind, diagnostic.Line));
    }

    [TestMethod]
    public void AFormsWindowState_IsRead_AndOneVBDoesNotHaveIsReported()
    {
        var read = VB6FormReader.Read(Form("   WindowState     =   2  'Maximized"));
        var refused = VB6FormReader.Read(Form("   WindowState     =   3"));

        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual(WindowState.Maximized, read.Form!.Root.Get(Properties.WindowState));
        Assert.AreEqual(VB6ImportDiagnosticKind.InvalidValue, refused.Diagnostics.Single().Kind);
        Assert.IsFalse(refused.Form!.Root.IsSet(Properties.WindowState));
    }

    [TestMethod]
    public void APaletteColour_IsNoColourTheModelHolds_SoItIsKeptAsText()
    {
        var import = VB6FormReader.Read(Form(Label("BackColor       =   &H02C0C0C0&")));

        Assert.Contains(new UnmodelledProperty("BackColor", "&H02C0C0C0&"), import.Form!.Find("Label1")!.UnmodelledProperties);
        Assert.AreEqual(VB6ImportDiagnosticKind.InvalidValue, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void ACitationWithNoCompanion_IsKeptAsText_AndReported()
    {
        var import = VB6FormReader.Read(Form(Label("Caption         =   \"Form1.frx\":0000")));

        Assert.Contains(new UnmodelledProperty("Caption", "\"Form1.frx\":0000"), import.Form!.Find("Label1")!.UnmodelledProperties);
        Assert.AreEqual(VB6ImportDiagnosticKind.MissingCompanion, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    [DataRow("Caption         =   \"Form1.frx\":0010", DisplayName = "an offset past the end")]
    [DataRow("Caption         =   $\"Form1.frx\":0000", DisplayName = "a length past the end")]
    public void ACitationOfNoRecord_IsKeptAsText_AndReported(string caption)
    {
        var import = VB6FormReader.Read(Form(Label(caption)), Bytes(0x05, 0x00, 0x00, 0x00, (byte)'a'));

        Assert.IsFalse(import.Form!.Find("Label1")!.IsSet(Properties.Caption));
        Assert.AreEqual(VB6ImportDiagnosticKind.MissingRecord, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void AShortStringRecord_IsReadUpToItsFirstNul()
    {
        // A 4-byte length cited as a short string: VB6 takes its first byte as the length and reads an empty caption.
        var import = VB6FormReader.Read(Form(Label("Caption         =   \"Form1.frx\":0000")), Bytes(0x02, 0x00, 0x00, 0x00, (byte)'a', (byte)'b'));

        Assert.AreEqual("", import.Form!.Find("Label1")!.Get(Properties.Caption));
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    public void AStringRecord_IsDecodedWithTheOptionsCodePage()
    {
        var import = VB6FormReader.Read(Form(Label("Caption         =   \"Form1.frx\":0000")), Bytes(0x04, 0x63, 0x61, 0x66, 0xE9));

        Assert.AreEqual("café", import.Form!.Find("Label1")!.Get(Properties.Caption));
    }

    [TestMethod]
    public void AListCitedAsALongString_IsAValueTheListCannotHold()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.ListBox List1 ", "      List            =   $\"Form1.frx\":0000", "   End"),
            Bytes(0x00, 0x00));

        Assert.AreEqual(VB6ImportDiagnosticKind.InvalidValue, import.Diagnostics.Single().Kind);
        Assert.Contains(new UnmodelledProperty("List", "$\"Form1.frx\":0000"), import.Form!.Find("List1")!.UnmodelledProperties);
    }

    [TestMethod]
    public void AnEmptyList_IsTwoBytes()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.ListBox List1 ", "      List            =   \"Form1.frx\":0000", "   End"),
            Bytes(0x00, 0x00));

        Assert.IsEmpty(import.Form!.Find("List1")!.Get(Properties.Items));
        Assert.IsEmpty(import.Diagnostics);
    }

    // VB6 writes ItemData before List, and reads them in either order; an item the data does not reach has 0, and data past the items is no item's.
    // An item's value is its number, unless every item's is 0.
    [TestMethod]
    [DataRow("ListBox", true, new[] { "1", "20" }, "Long 1, Long 20", DisplayName = "a ListBox")]
    [DataRow("ComboBox", true, new[] { "1", "20" }, "Long 1, Long 20", DisplayName = "a ComboBox")]
    [DataRow("ListBox", false, new[] { "1", "20" }, "Long 1, Long 20", DisplayName = "the List first")]
    [DataRow("ListBox", true, new[] { "-7" }, "Long -7, Long 0", DisplayName = "ItemData shorter than the List")]
    [DataRow("ListBox", true, new[] { "1", "20", "300" }, "Long 1, Long 20", DisplayName = "ItemData longer than the List")]
    [DataRow("ListBox", true, new[] { "0", "20" }, "Long 0, Long 20", DisplayName = "a 0 beside another number")]
    [DataRow("ListBox", true, new[] { "0", "0", "300" }, "String Oak, String Pine", DisplayName = "no item with a number but 0")]
    public void AListsItems_HaveTheItemDataOfTheirPlaces(string className, bool dataFirst, string[] data, string expected)
    {
        static byte[] Record(string[] items) =>
            [(byte)items.Length, 0, 0, 0, .. items.SelectMany(item => new byte[] { (byte)item.Length, 0 }.Concat(item.Select(c => (byte)c)))];
        var texts = Record(["Oak", "Pine"]);
        var list = "      List            =   \"Form1.frx\":0000";
        var itemData = $"      ItemData        =   \"Form1.frx\":{texts.Length:X4}";

        var import = VB6FormReader.Read(
            Form([$"   Begin VB.{className} List1 ", .. dataFirst ? new[] { itemData, list } : [list, itemData], "   End"]), [.. texts, .. Record(data)]);

        var component = import.Form!.Find("List1")!;
        CollectionAssert.AreEqual(new[] { "Oak", "Pine" }, component.ItemTexts());
        Assert.AreEqual(expected, string.Join(", ", component.Get(Properties.Items).Select(item => $"{item.Value.Kind} {item.Value.ToText(CultureInfo.InvariantCulture)}")));
        Assert.IsEmpty(import.Diagnostics);
        Assert.IsEmpty(component.UnmodelledProperties);
    }

    [TestMethod]
    public void AControlsDragIcon_IsReadFromTheCompanion()
    {
        var companion = Bytes(10, 0, 0, 0, 0x6C, 0x74, 0, 0, 2, 0, 0, 0, 0x42, 0x4D);
        var import = VB6FormReader.Read(Form("   Begin VB.Label Label1 ", "      DragIcon        =   \"Form1.frx\":0000", "   End"), companion);

        CollectionAssert.AreEqual(Bytes(0x42, 0x4D), import.Form!.Find("Label1")!.Get(Properties.DragIcon));
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    public void AControlsDragMode_IsKeptAsText()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.Label Label1 ", "      DragMode        =   1", "   End"));

        CollectionAssert.AreEqual(new[] { new UnmodelledProperty("DragMode", "1") }, import.Form!.Find("Label1")!.UnmodelledProperties);
        Assert.AreEqual(DragMode.Manual, import.Form.Find("Label1")!.Get(Properties.DragMode));
    }

    [TestMethod]
    public void AControlsDragMode_IsRDForms_WhereTheFormIsReadForItsPort()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.Label Label1 ", "      DragMode        =   1  'Automatic", "   End"),
            options: new VB6ImportOptions { PortsDragMode = true });

        Assert.AreEqual(DragMode.Automatic, import.Form!.Find("Label1")!.Get(Properties.DragMode));
        Assert.IsEmpty(import.Form.Find("Label1")!.UnmodelledProperties);
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    public void AListBoxsColumns_IsKeptAsText()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.ListBox List1 ", "      Columns         =   2", "   End"));

        CollectionAssert.AreEqual(new[] { new UnmodelledProperty("Columns", "2") }, import.Form!.Find("List1")!.UnmodelledProperties);
    }

    [TestMethod]
    public void AnItemDataItemThatIsNoNumber_IsNoRecordTheItemDataCanRead()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.ListBox List1 ", "      ItemData        =   \"Form1.frx\":0000", "   End"),
            Bytes(0x01, 0x00, 0x00, 0x00, 0x01, 0x00, (byte)'x'));

        Assert.AreEqual(VB6ImportDiagnosticKind.MissingRecord, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void AFontBagThatLeavesFieldsOut_KeepsTheDefaultFontsForThem()
    {
        var import = VB6FormReader.Read(Form(Label("BeginProperty Font ", "   name = \"Arial\"", "   size = 12", "EndProperty")));

        Assert.AreEqual(FormFont.Default with { Name = "Arial", Size = 12 }, import.Form!.Find("Label1")!.Get(Properties.Font));
    }

    // As measured with VB6: a font of the form's file holds the size VB6 draws it at, which is the size it reads back at Load.
    [TestMethod]
    [DataRow("MS Sans Serif", "8", 8.25)]
    [DataRow("MS Sans Serif", "10", 9.75)]
    [DataRow("Arial", "8", 8.25)]
    public void AFontBagsSize_IsHeldAtTheSizeItIsDrawnAt(string name, string size, double expected)
    {
        var import = VB6FormReader.Read(Form(Label("BeginProperty Font ", $"   name = \"{name}\"", $"   size = {size}", "EndProperty")));

        Assert.AreEqual(expected, import.Form!.Find("Label1")!.Get(Properties.Font).Size);
    }

    [TestMethod]
    public void AFontBagWithAFieldItCannotRead_IsKeptAsText_AndTheFormsFontIsNotTakenAsWell()
    {
        var import = VB6FormReader.Read(Form(["   BeginProperty Font ", "      name = \"Arial\"", "   EndProperty",
            .. Label("BeginProperty Font ", "   Weight = Bold", "EndProperty")]));
        var label = import.Form!.Find("Label1")!;

        Assert.AreEqual("Arial", import.Form.Root.Get(Properties.Font).Name);
        Assert.AreEqual(VB6ImportDiagnosticKind.InvalidValue, import.Diagnostics.Single().Kind);
        Assert.AreEqual("Font", label.UnmodelledProperties.Single().Name);
        Assert.IsFalse(label.IsSet(Properties.Font));
    }

    [TestMethod]
    public void AQuoteWrittenTwice_IsOneQuote_AndAValuesCommentIsNotItsValue()
    {
        var import = VB6FormReader.Read(Form(Label("Caption         =   \"say \"\"hi\"\"\"", "Alignment       =   1  'Right Justify")));
        var label = import.Form!.Find("Label1")!;

        Assert.AreEqual("say \"hi\"", label.Get(Properties.Caption));
        Assert.AreEqual(TextAlignment.RightJustify, label.Get(Properties.Alignment));
    }

    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    public void ADesignedAlignmentOfABox_IsItsCheckAlign(string type)
    {
        var import = VB6FormReader.Read(Form($"   Begin VB.{type} Box1 ", "      Alignment       =   1  'Right Justify", "   End"));

        var box = import.Form!.Find("Box1")!;
        Assert.AreEqual(CheckAlign.Right, box.Get(Properties.CheckAlign));
        Assert.IsEmpty(box.UnmodelledProperties);
    }

    [TestMethod]
    public void ABlockWithNoEnd_IsReported_AndWhatWasReadIsKept()
    {
        var import = VB6FormReader.Read("VERSION 5.00\r\nBegin VB.Form Form1 \r\n   Caption = \"x\"\r\n   Begin VB.Label Label1 \r\n");

        Assert.AreEqual("x", import.Form!.Root.Get(Properties.Caption));
        Assert.IsNotNull(import.Form.Find("Label1"));
        CollectionAssert.AreEqual(new[] { (VB6ImportDiagnosticKind.UnbalancedBlock, 2), (VB6ImportDiagnosticKind.UnbalancedBlock, 4) },
            import.Diagnostics.Select(d => (d.Kind, d.Line)).ToArray());
        Assert.AreEqual("", import.ModuleText);
    }

    [TestMethod]
    public void AnEndPropertyWithNoBeginProperty_IsReportedAsClosingNothing()
    {
        var import = VB6FormReader.Read(Form("   EndProperty"));

        Assert.AreEqual((VB6ImportDiagnosticKind.UnmatchedEnd, 6), (import.Diagnostics.Single().Kind, import.Diagnostics.Single().Line));
    }

    [TestMethod]
    public void ALineThatIsNoPropertyBeginOrEnd_IsReported()
    {
        var import = VB6FormReader.Read(Form("   Caption"));

        Assert.AreEqual(VB6ImportDiagnosticKind.MalformedLine, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void LinesEndingInALoneLineFeed_AreLinesToo_AndTheModuleTextKeepsItsOwnEndings()
    {
        var import = VB6FormReader.Read("VERSION 5.00\nBegin VB.Form Form1 \n   Caption = \"x\"\nEnd\nAttribute VB_Name = \"Form1\"\r\nSub A()\n");

        Assert.AreEqual("x", import.Form!.Root.Get(Properties.Caption));
        Assert.AreEqual("Attribute VB_Name = \"Form1\"\r\nSub A()\n", import.ModuleText);
        Assert.AreEqual(5, import.ModuleLine);
    }

    [TestMethod]
    public void ALibraryNamedByAProjectPath_IsReported_AndNotListed()
    {
        var import = VB6FormReader.Read("VERSION 5.00\r\nObject = *\\A..\\Controls\\Controls.vbp\r\n" + Form()[14..]);

        Assert.IsEmpty(import.Form!.ControlLibraries);
        var diagnostic = import.Diagnostics.Single();
        Assert.AreEqual((VB6ImportDiagnosticKind.UnreadLibraryReference, VB6ImportSeverity.Information, 2),
            (diagnostic.Kind, diagnostic.Severity, diagnostic.Line));
    }

    [TestMethod]
    public void AMenuInsideAControl_IsPlacedInTheForm()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.Frame Frame1 ", "      Begin VB.Menu mnuFile ", "      End", "   End"));

        Assert.AreSame(import.Form!.Root, import.Form.Find("mnuFile")!.Container);
        Assert.AreEqual(VB6ImportDiagnosticKind.MisplacedComponent, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void AnIndexThatIsNoNumber_IsReported_KeptAsText_AndTheComponentIsNoArrayElement()
    {
        var import = VB6FormReader.Read(Form(Label("Index           =   \"a\"")));
        var label = import.Form!.Find("Label1")!;

        Assert.IsNull(label.Index);
        Assert.Contains(new UnmodelledProperty("Index", "\"a\""), label.UnmodelledProperties);
        Assert.AreEqual(VB6ImportDiagnosticKind.InvalidValue, import.Diagnostics.Single().Kind);
    }

    // VB6 loads a file's text whole where it is longer than the box's MaxLength, native and p-code agreeing.
    [TestMethod]
    public void ATextBoxsLines_Mask_AndLimit_AreRead_AndATextLongerThanTheLimitIsReadWhole()
    {
        var import = VB6FormReader.Read(Form(
            "   Begin VB.TextBox Text1 ",
            "      MaxLength       =   3",
            "      MultiLine       =   -1  'True",
            "      PasswordChar    =   \"*\"",
            "      ScrollBars      =   2  'Vertical",
            "      Text            =   \"abcdef\"",
            "   End",
            "   Begin VB.TextBox Text2 ",
            "      MaxLength       =   70000",
            "   End"));
        var text1 = import.Form!.Find("Text1")!;
        var text2 = import.Form!.Find("Text2")!;

        Assert.AreEqual(3, text1.Get(Properties.MaxLength));
        Assert.IsTrue(text1.Get(Properties.MultiLine));
        Assert.AreEqual("*", text1.Get(Properties.PasswordChar));
        Assert.AreEqual(ScrollBars.Vertical, text1.Get(Properties.ScrollBars));
        Assert.AreEqual("abcdef", text1.Get(Properties.TextValue));
        Assert.IsEmpty(text1.UnmodelledProperties);
        Assert.AreEqual(VB6ImportDiagnosticKind.InvalidValue, import.Diagnostics.Single().Kind);
        Assert.AreEqual(new UnmodelledProperty("MaxLength", "70000"), text2.UnmodelledProperties.Single());
    }

    [TestMethod]
    public void APictureBoxsFontTransparent_IsRead()
    {
        var import = VB6FormReader.Read(Form(
            "   Begin VB.PictureBox Picture1 ",
            "      FontTransparent =   0   'False",
            "   End"));
        var picture = import.Form!.Find("Picture1")!;

        Assert.IsFalse(picture.Get(Properties.FontTransparent));
        Assert.IsEmpty(picture.UnmodelledProperties);
    }

    [TestMethod]
    public void AComboBoxsIntegralHeight_IsRead_AndIsTrueWhereTheFileLeavesItOut()
    {
        var import = VB6FormReader.Read(Form(
            "   Begin VB.ComboBox Combo1 ",
            "      IntegralHeight  =   0   'False",
            "      Style           =   1  'Simple Combo",
            "   End",
            "   Begin VB.ComboBox Combo2 ",
            "      Style           =   1  'Simple Combo",
            "   End"));

        Assert.IsFalse(import.Form!.Find("Combo1")!.Get(Properties.IntegralHeight));
        Assert.IsTrue(import.Form.Find("Combo2")!.Get(Properties.IntegralHeight));
        Assert.IsEmpty(import.Diagnostics);
    }

    // Its file has no Orientation where it is horizontal, and 1 where it is vertical, whatever its shape.
    [TestMethod]
    [DataRow("MSComctlLib.ProgressBar", null, ControlOrientation.Horizontal)]
    [DataRow("MSComctlLib.ProgressBar", "0", ControlOrientation.Horizontal)]
    [DataRow("MSComctlLib.ProgressBar", "1", ControlOrientation.Vertical)]
    [DataRow("ComctlLib.ProgressBar", null, ControlOrientation.Horizontal)]
    public void AProgressBar_IsReadWithItsOrientation_AndItsScrollingIsKeptAsText(string typeName, string? stored, ControlOrientation expected)
    {
        string[] orientation = stored is null ? [] : [$"      Orientation     =   {stored}"];
        var import = VB6FormReader.Read(Form([$"   Begin {typeName} Bar1 ", "      Height          =   3000", "      Width           =   300",
            .. orientation, "      Scrolling       =   1", "   End"]));
        var bar = import.Form!.Find("Bar1")!;

        Assert.AreSame(ComponentClasses.ProgressBar, bar.Class);
        Assert.AreEqual(expected, bar.Get(Properties.Orientation));
        Assert.AreEqual(new UnmodelledProperty("Scrolling", "1"), bar.UnmodelledProperties.Single());
    }

    [TestMethod]
    public void AMessage_IsInTheCurrentUICulture()
    {
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("fr-CA");
            var french = VB6FormReader.Read(Form(Label("Alignment = 7"))).Diagnostics.Single().Message;
            CultureInfo.CurrentUICulture = new CultureInfo("en-CA");
            var english = VB6FormReader.Read(Form(Label("Alignment = 7"))).Diagnostics.Single().Message;

            Assert.AreEqual("La propriété Alignment de Label1 a une valeur non valide; elle est donc conservée sous forme de texte.", french);
            Assert.AreEqual("Property Alignment in Label1 has an invalid value, so it is kept as text.", english);
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    // A form's lines start at line 6.
    [TestMethod]
    [DataRow(null, "ControlBox      =   0   'False", "Form1", "ControlBox", "0", 6, DisplayName = "a form's ControlBox")]
    [DataRow("VB.ListBox List1", "Columns         =   2", "List1", "Columns", "2", 7, DisplayName = "a ListBox's Columns")]
    [DataRow("VB.CommandButton cmd", "HelpContextID   =   5\nIndex           =   2", "cmd(2)", "HelpContextID", "5", 7,
        DisplayName = "a control array element's HelpContextID")]
    [DataRow("VB.Label Label1", "LinkItem        =   \"R1'C1\"", "Label1", "LinkItem", "\"R1'C1\"", 7, DisplayName = "a quoted value is whole")]
    [DataRow("VB.Label Label1", "LinkTopic       =   \"Excel|Sheet1\"", "Label1", "LinkTopic", "\"Excel|Sheet1\"", 7,
        DisplayName = "a control's LinkTopic")]
    [DataRow("MSComctlLib.ImageList ImageList1", "hImageList      =   1", "ImageList1", "hImageList", "1", 7, DisplayName = "MSComctlLib's")]
    public void APropertyRDFormsDoesNotHave_IsReported_WithItsLineControlAndValue(string? block, string lines, string component,
        string property, string value, int line)
    {
        var import = InCulture("en-CA", () => VB6FormReader.Read(Form(Placed(block, lines.Split('\n')))));

        var diagnostic = import.Diagnostics.Single();
        Assert.AreEqual((VB6ImportDiagnosticKind.UnmodelledProperty, VB6ImportSeverity.Warning, line),
            (diagnostic.Kind, diagnostic.Severity, diagnostic.Line));
        Assert.AreEqual($"RDForms has no property {property} for {component}, so its value, {value}, is kept as text and has no effect.",
            diagnostic.Message);
    }

    [TestMethod]
    public void APropertyBagRDFormsDoesNotHave_IsReported_WithoutItsText()
    {
        var import = InCulture("en-CA", () => VB6FormReader.Read(Form(Label("BeginProperty DataFormat ", "   Type = 1", "EndProperty"))));

        var diagnostic = import.Diagnostics.Single();
        Assert.AreEqual((VB6ImportDiagnosticKind.UnmodelledProperty, 7), (diagnostic.Kind, diagnostic.Line));
        Assert.AreEqual("RDForms has no property DataFormat for Label1, so it is kept as text and has no effect.", diagnostic.Message);
    }

    // What VB6's library does not declare only the designer writes; the root's LinkTopic is in every form VB6 saves; the model has a
    // form's outer Width and a TextBox's run-time SelStart.
    [TestMethod]
    [DataRow(null, "LinkTopic       =   \"Form1\"", "LinkTopic")]
    [DataRow(null, "LockControls    =   -1  'True", "LockControls")]
    [DataRow(null, "Width           =   4500", "Width")]
    [DataRow("VB.Label Label1", "_ExtentX        =   2646", "_ExtentX")]
    [DataRow("VB.TextBox Text1", "SelStart        =   3", "SelStart")]
    public void WhatTheDesignerAloneWrites_OrTheModelHas_IsKeptAndNotReported(string? block, string line, string property)
    {
        var import = VB6FormReader.Read(Form(Placed(block, line)));

        var instance = import.Form!.Components.Last();
        Assert.IsTrue(instance.UnmodelledProperties.Any(p => p.Name == property));
        Assert.IsEmpty(import.Diagnostics, string.Join("; ", import.Diagnostics));
    }

    [TestMethod]
    public void APropertyWrittenTwice_IsReportedOnce()
    {
        var import = InCulture("en-CA", () => VB6FormReader.Read(Form("   ControlBox      =   0   'False", "   controlbox      =   -1  'True")));

        Assert.Contains("its value, 0,", import.Diagnostics.Single().Message);
        Assert.HasCount(2, import.Form!.Root.UnmodelledProperties);
    }

    [TestMethod]
    [DataRow("Index           =   \"a\"")]
    [DataRow("BeginProperty Font \n   Weight = \"heavy\"\nEndProperty")]
    public void AnInvalidIndexOrFont_IsReportedOnce(string lines)
    {
        var import = VB6FormReader.Read(Form(Label(lines.Split('\n'))));

        Assert.AreEqual(VB6ImportDiagnosticKind.InvalidValue, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void TheReportOfAPropertyRDFormsDoesNotHave_IsFrenchInFrench()
    {
        var messages = InCulture("fr-CA", () => VB6FormReader.Read(Form(["   ControlBox      =   0   'False",
            .. Label("BeginProperty DataFormat ", "EndProperty")]))).Diagnostics.Select(d => d.Message).ToArray();

        CollectionAssert.AreEqual(new[]
        {
            "RDForms n'a pas de propriété ControlBox pour Form1; sa valeur, 0, est donc conservée sous forme de texte et n'a aucun effet.",
            "RDForms n'a pas de propriété DataFormat pour Label1; elle est donc conservée sous forme de texte et n'a aucun effet.",
        }, messages);
    }

    // The lines in a block of the class and name given, or, with none, the form's own.
    private static string[] Placed(string? block, params string[] lines) =>
        block is null ? [.. lines.Select(l => "   " + l)] : ["   Begin " + block + " ", .. lines.Select(l => "      " + l), "   End"];

    private static VB6FormImport InCulture(string name, Func<VB6FormImport> read)
    {
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(name);
            return read();
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }
}
