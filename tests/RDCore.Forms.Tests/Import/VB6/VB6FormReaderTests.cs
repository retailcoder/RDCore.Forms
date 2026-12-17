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

    // VB6 raised no Change for a CheckBox, an OptionButton or a ListBox: such a sub was never a handler, and RDForms makes it one.
    [TestMethod]
    public void ANameChangeSub_OfACheckBoxAnOptionButtonOrAListBox_IsReportedAsAHandlerThatNowRuns()
    {
        var text = Form(
            "   Begin VB.CheckBox Check1 ", "   End",
            "   Begin VB.OptionButton Option1 ", "   End",
            "   Begin VB.ListBox List1 ", "   End",
            "   Begin VB.TextBox Text1 ", "   End") +
            "Private Sub Check1_Change()\r\nEnd Sub\r\n" +
            "Private Sub option1_change(Index As Integer)\r\nEnd Sub\r\n" +
            "Private Sub List1_Click()\r\nEnd Sub\r\n" +
            "Private Sub List1_Change()\r\nEnd Sub\r\n" +
            "Private Sub Text1_Change()\r\nEnd Sub\r\n" +
            "Private Static Sub Option1_Change()\r\nEnd Sub\r\n" +
            "Private Sub Missing_Change()\r\nEnd Sub\r\n";

        var import = VB6FormReader.Read(text);

        var reported = import.Diagnostics.Where(d => d.Kind == VB6ImportDiagnosticKind.ChangeHandlerNowLive).ToList();
        CollectionAssert.AreEqual(
            new[] { "Check1_Change", "option1_change", "List1_Change", "Option1_Change" },
            reported.Select(d => d.Port!.Arguments.Single()).ToArray());
        Assert.IsTrue(reported.All(d => d.Port!.Code == "RDC40014" && d.Message == d.Port.Message));
        CollectionAssert.AreEqual(
            reported.Select(d => text.Split("\r\n")[d.Line - 1]).ToArray(),
            new[] { "Private Sub Check1_Change()", "Private Sub option1_change(Index As Integer)", "Private Sub List1_Change()",
                "Private Static Sub Option1_Change()" });
    }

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
    [DataRow("0", SpecialEffect.Flat)]
    [DataRow("1", SpecialEffect.Sunken)]
    public void ATextBoxsAppearance_IsReadAsItsSpecialEffect(string appearance, SpecialEffect expected)
    {
        var import = VB6FormReader.Read(Form("   Begin VB.TextBox Text1 ", "      Appearance      =   " + appearance, "   End"));

        Assert.AreEqual(expected, import.Form!.Find("Text1")!.Get(Properties.SpecialEffect));
        Assert.IsEmpty(import.Form.Find("Text1")!.UnmodelledProperties);
        Assert.IsEmpty(import.Diagnostics);
    }

    // a root reads a property through the port map as a control does: an MDIForm's and a UserControl's Appearance is their SpecialEffect.
    [TestMethod]
    [DataRow("MDIForm", "0", SpecialEffect.Flat)]
    [DataRow("MDIForm", "1", SpecialEffect.Sunken)]
    [DataRow("UserControl", "0", SpecialEffect.Flat)]
    public void ARootsAppearance_IsReadAsItsSpecialEffect(string root, string appearance, SpecialEffect expected)
    {
        var import = VB6FormReader.Read($"VERSION 5.00\r\nBegin VB.{root} {root}1 \r\n   Appearance      =   {appearance}\r\nEnd\r\n");

        Assert.AreEqual(expected, import.Form!.Root.Get(Properties.SpecialEffect));
        Assert.IsEmpty(import.Form.Root.UnmodelledProperties);
        Assert.IsEmpty(import.Diagnostics);
    }

    [TestMethod]
    public void ATextBoxWithNoAppearance_IsSunken_AsVB6sDefaultIs3D()
    {
        var import = VB6FormReader.Read(Form("   Begin VB.TextBox Text1 ", "   End"));

        Assert.AreEqual(SpecialEffect.Sunken, import.Form!.Find("Text1")!.Get(Properties.SpecialEffect));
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

        Assert.IsEmpty(import.Form!.Find("List1")!.Get(Properties.List));
        Assert.IsEmpty(import.Diagnostics);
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
        Assert.AreEqual("abcdef", text1.Get(Properties.Text));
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
}
