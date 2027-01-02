using System.Globalization;
using Avalonia;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Import.MSForms;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.Forms.Xaml;
using RDCore.SDK.Forms;
using static RDCore.Forms.Tests.Controls.PictureControlTests;
using static RDCore.Forms.Tests.Model.TestPictures;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Import.MSForms;

// The fixtures: AllControls.storage is a form's storage holding one control of each Microsoft Forms class, with no .frx
// header; Resources.frx and ExampleView.frx are two exported UserForms' companions, with their .frm files. TripleState.frx is the
// companion of a form made and exported in Excel, embedded in this assembly.
[TestClass]
public sealed class MSFormsFormReaderTests
{
    private const double Delta = 1e-9;

    private CultureInfo? culture;

    // the messages a test reads are English, unless it sets another culture.
    [TestInitialize]
    public void InEnglish()
    {
        culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo("en-CA");
    }

    [TestCleanup]
    public void RestoreCulture() => CultureInfo.CurrentUICulture = culture!;

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Import", "MSForms", "Fixtures", name);

    private static string Text(string name) => File.ReadAllText(Fixture(name));

    private static byte[] Bytes(string name) => File.ReadAllBytes(Fixture(name));

    private static string UserForm(string name, params string[] properties) =>
        string.Join("\r\n", [
            "VERSION 5.00",
            "Begin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} " + name + " ",
            .. properties.Select(p => "   " + p),
            "End",
            "Attribute VB_Name = \"" + name + "\"",
            "Option Explicit",
            ""]);

    private static MSFormsFormImport AllControls(Func<MSFormsControl, MSFormsControl>? change = null)
    {
        var design = MSFormsReader.Read(Bytes("AllControls.storage"));
        return MSFormsFormReader.Read(UserForm("AllControls", "Caption = \"All controls\"", "ClientHeight = 3600", "ClientWidth = 4800"),
            change is null ? design : new MSFormsDesign(Changed(design.Form, change)));
    }

    private static MSFormsControl Changed(MSFormsControl control, Func<MSFormsControl, MSFormsControl> change) =>
        change(control with { Children = [.. control.Children.Select(child => Changed(child, change))] });

    private static Func<MSFormsControl, MSFormsControl> Site(string name, Func<MSFormsSite, MSFormsSite> change) =>
        control => control.Name == name ? control with { Site = change(control.Site!) } : control;

    private static byte[] Patched(byte[] bytes, byte[] find, byte[] replacement)
    {
        var at = bytes.AsSpan().IndexOf(find);
        Assert.IsGreaterThanOrEqualTo(0, at);
        var patched = bytes.ToArray();
        replacement.CopyTo(patched, at);
        return patched;
    }

    private static ComponentInstance Find(MSFormsFormImport import, string name) => import.Form!.Find(name) ?? throw new AssertFailedException(name);

    [TestMethod]
    public void AUserForm_IsAnRDFormsForm_SizedByItsClientRectangle_InDip()
    {
        var import = MSFormsFormReader.ReadFile(Fixture("Resources.frm"));
        var root = import.Form!.Root;

        Assert.AreSame(ComponentClasses.Form, root.Class);
        Assert.AreEqual("Resources", root.Name);
        Assert.AreEqual("Resources", root.Get(P.Caption));
        Assert.AreEqual(6900 / 15d, root.Get(P.Width), Delta);
        Assert.AreEqual(4500 / 15d, root.Get(P.Height), Delta);
        Assert.AreEqual(120 / 15d, root.Get(P.Left), Delta);
        Assert.AreEqual(465 / 15d, root.Get(P.Top), Delta);
        Assert.AreEqual(StartUpPosition.CenterScreen, root.Get(P.StartUpPosition));
        // 7.8 points, drawn on 10 whole pixels.
        Assert.AreEqual(new FormFont("Tahoma", 7.5, FormFont.NormalWeight, false, false, false, 0), root.Get(P.Font));
        Assert.StartsWith("Attribute VB_Name = \"Resources\"", import.ModuleText);
        Assert.AreEqual(11, import.ModuleLine);
        Assert.AreEqual(BackStyle.Transparent, Find(import, "ValidationErrorIcon").Get(P.BackStyle));
        Assert.IsEmpty(import.Diagnostics);
    }

    // the size is in DIP, and so is the form's default scale.
    [TestMethod]
    public void AUserForm_WithOnlyAnInsideSize_IsThatSizeInDip_AndSoIsItsScale()
    {
        var design = MSFormsReader.Read(Bytes("AllControls.storage"));
        var root = MSFormsFormReader.Read(UserForm("AllControls", "Caption = \"All controls\""), design).Form!.Root;

        Assert.AreEqual(design.Form.Properties.Get<double>("InsideWidth") / 0.75, root.Get(P.Width), Delta);
        Assert.AreEqual(design.Form.Properties.Get<double>("InsideHeight") / 0.75, root.Get(P.Height), Delta);
        Assert.AreEqual(ScaleMode.Pixel, root.Get(P.ScaleMode));
        Assert.IsFalse(root.IsSet(P.ScaleWidth));
        Assert.IsFalse(root.IsSet(P.ScaleHeight));
    }

    [TestMethod]
    public void AControlsPlace_IsInDip_AndItsSiteAndPropertiesArePorted()
    {
        var import = MSFormsFormReader.ReadFile(Fixture("Resources.frm"));
        var icon = Find(import, "ValidationErrorIcon");
        var name = Find(import, "ValidationErrorIconName");

        Assert.AreSame(ComponentClasses.Image, icon.Class);
        Assert.AreEqual(11.990551181102362 / 0.75, icon.Get(P.Left), Delta);
        Assert.AreEqual(72 / 0.75, icon.Get(P.Top), Delta);
        Assert.AreEqual(12.018897637795275 / 0.75, icon.Get(P.Width), Delta);
        Assert.IsFalse(icon.Get(P.Visible));
        Assert.AreEqual(822, icon.Get(P.Picture)!.Length);
        Assert.AreEqual((short)1, name.Get(P.TabIndex));
        Assert.AreEqual(700, name.Get(P.Font).Weight);
        Assert.AreEqual("ValidationErrorIcon", name.Get(P.Caption));
    }

    [TestMethod]
    public void EveryModelledClass_IsReadAsTheRDFormsClassItPortsTo_AndFramesHoldTheirControls()
    {
        var import = AllControls();

        Assert.AreEqual("All controls", import.Form!.Root.Get(P.Caption));
        foreach (var (name, typeName) in new[]
        {
            ("Caption1", "RDForms.Label"), ("Entry", "RDForms.TextBox"), ("Choices", "RDForms.ComboBox"), ("Items", "RDForms.ListBox"),
            ("Toggle1", "RDForms.CheckBox"), ("Option1", "RDForms.OptionButton"), ("Go", "RDForms.CommandButton"),
            ("Scroller", "RDForms.ScrollBar"), ("Picture1", "RDForms.Image"), ("Outer", "RDForms.Frame"), ("Inner", "RDForms.Frame"),
            ("Switch", "RDForms.ToggleButton"), ("Spinner", "RDForms.SpinButton"), ("Tabs", "RDForms.MultiPage"), ("Pages", "RDForms.MultiPage"),
            ("Page1", "RDForms.Page"), ("Page2", "RDForms.Page"),
        })
        {
            Assert.AreEqual(typeName, Find(import, name).Class.TypeName, name);
        }

        Assert.AreEqual("Outer", Find(import, "OuterEntry").Container!.Name);
        Assert.AreEqual("Outer", Find(import, "Inner").Container!.Name);
        Assert.AreEqual("Inner", Find(import, "InnerCheck").Container!.Name);
        Assert.AreSame(import.Form.Root, Find(import, "Outer").Container);
        Assert.AreEqual(216 / 0.75, Find(import, "Outer").Get(P.Width), Delta);
        Assert.AreEqual(144 / 0.75, Find(import, "Outer").Get(P.Height), Delta);
        Assert.AreEqual(72 / 0.75, Find(import, "Items").Get(P.Height), Delta);
        // 8 points, drawn at the bitmap font's own 8.25.
        Assert.AreEqual(new FormFont("MS Sans Serif", 8.25, FormFont.NormalWeight, false, false, false, 0), Find(import, "Entry").Get(P.Font));
    }

    // The whole port of a form: every component, in its container and its place, in the format of a new form, with every value it set.
    [TestMethod]
    public void AUserForm_IsPortedWhole_InTheFormatOfANewForm()
    {
        var form = AllControls().Form!;

        var ported = FormXaml.Read(FormXaml.WritePorted(form)).Form!;

        Assert.AreEqual(FormXaml.NewFormat, form.Format);
        Assert.AreEqual(FormXaml.NewFormat, ported.Format);
        CollectionAssert.AreEqual(Described(form), Described(ported));

        static string[] Described(FormDefinition form) => [.. form.Components.Select(c =>
            $"{c.Container?.Name}/{c.Name} {c.Class.TypeName}: {string.Join(", ", c.SetValues.Select(set => set.Key.Name).Order(StringComparer.Ordinal))}")];
    }

    // every class of the form is modelled: nothing is kept as an unmodelled component, and nothing is reported.
    [TestMethod]
    public void AFormOfModelledClasses_KeepsNoUnmodelledComponent_AndReportsNothing()
    {
        var import = AllControls();

        Assert.IsEmpty(import.Form!.Root.UnmodelledContents);
        Assert.IsEmpty(import.Diagnostics, string.Join("\n", import.Diagnostics));
    }

    // a class the model lacks, such as an ActiveX control's, is kept with no text, and the controls it holds left out.
    [TestMethod]
    public void AClassTheModelLacks_IsKeptAsAnUnmodelledComponent_AndReported()
    {
        var classId = new Guid("12345678-1234-1234-1234-123456789ABC");
        var import = AllControls(control => control.Name == "Pages" ? control with { Kind = MSFormsControlKind.Other, ClassId = classId } : control);
        var unmodelled = import.Form!.Root.UnmodelledContents.Single();

        Assert.AreEqual("Pages", unmodelled.Name);
        Assert.AreEqual("{12345678-1234-1234-1234-123456789ABC}", unmodelled.TypeName);
        Assert.AreEqual(0, unmodelled.Text.Length);
        Assert.IsNull(import.Form.Find("Page1"));
        Assert.IsNull(import.Form.Find("FirstPageEntry"));
        Assert.IsNull(import.Form.Find("SecondPageGo"));

        var reported = import.Diagnostics.Single();
        Assert.AreEqual(MSFormsImportDiagnosticKind.UnmodelledClass, reported.Kind);
        Assert.AreEqual("Pages", reported.Component);
        Assert.AreEqual(MSFormsImportSeverity.Information, reported.Severity);
        StringAssert.Contains(reported.Message, "4");
    }

    // a MultiPage is an RDForms.MultiPage holding its pages in their tabs' order, each an RDForms.Page with its tab's caption and the
    // controls it holds; a page fills its MultiPage, so its size is not kept.
    [TestMethod]
    public void AMultiPage_IsAnRDFormsMultiPage_AndEachPageHasItsCaption_AndHoldsItsControls()
    {
        // the first page's caption, in the MultiPage's tab row.
        var storage = Patched(Bytes("AllControls.storage"), [0x05, 0, 0, 0x80, .. "Page1"u8], [0x05, 0, 0, 0x80, .. "First"u8]);
        var import = MSFormsFormReader.Read(UserForm("AllControls", "Caption = \"All controls\""), MSFormsReader.Read(storage));
        var pages = Find(import, "Pages");

        Assert.AreSame(ComponentClasses.MultiPage, pages.Class);
        CollectionAssert.AreEqual(new[] { "Page1", "Page2" }, pages.Contents.Select(page => page.Name).ToArray());
        Assert.IsTrue(pages.Contents.All(page => page.Class == ComponentClasses.Page));
        Assert.AreEqual("First", Find(import, "Page1").Get(P.Caption));
        Assert.AreEqual("Page2", Find(import, "Page2").Get(P.Caption));
        Assert.AreSame(Find(import, "Page1"), Find(import, "FirstPageEntry").Container);
        Assert.AreSame(Find(import, "Page2"), Find(import, "SecondPageGo").Container);
        Assert.IsFalse(Find(import, "Page1").UnmodelledProperties.Any(p => p.Name is "Width" or "Height"));
        Assert.IsEmpty(import.Diagnostics, string.Join("\n", import.Diagnostics));
    }

    // a TabStrip is an RDForms.MultiPage with an empty page for each of its tabs, in their order, each with its name and its caption.
    [TestMethod]
    public void ATabStrip_IsAnRDFormsMultiPage_WithAPageForEachTab()
    {
        // the second tab's caption; its name follows the captions.
        var storage = Patched(Bytes("AllControls.storage"), [0x04, 0, 0, 0x80, .. "Tab2"u8], [0x04, 0, 0, 0x80, .. "Last"u8]);
        var import = MSFormsFormReader.Read(UserForm("AllControls", "Caption = \"All controls\""), MSFormsReader.Read(storage));
        var tabs = Find(import, "Tabs");

        Assert.AreSame(ComponentClasses.MultiPage, tabs.Class);
        Assert.AreEqual("Tab1:Tab1 Tab2:Last", string.Join(" ", tabs.Contents.Select(page => $"{page.Name}:{page.Get(P.Caption)}")));
        Assert.IsTrue(tabs.Contents.All(page => page.Class == ComponentClasses.Page && page.Contents.Count == 0));
        Assert.IsFalse(tabs.UnmodelledProperties.Any(p => p.Name == "Tabs"));
        Assert.IsEmpty(import.Diagnostics, string.Join("\n", import.Diagnostics));
    }

    // Each of a tab's values goes on its page, and a tab without a name has one: a component of a form has a name.
    [TestMethod]
    public void ATabsValues_AreItsPages_AndATabWithNoName_HasOne()
    {
        var import = AllControls(control => control.Name == "Tabs" ? control with
        {
            Properties = WithValue(control.Properties, "Tabs", (IReadOnlyList<MSFormsTab>)
            [
                new("R&D first", "Tab1", "the tip", "t", 'f', Visible: false, Enabled: false),
                new("Plain", "", "", "", '\0', Visible: true, Enabled: true),
                new("Other", "Entry", "", "", 'z', Visible: true, Enabled: true),
            ]),
        } : control);
        var pages = Find(import, "Tabs").Contents;

        Assert.AreEqual("Tab1|R&&D &first|the tip|t|False|False; Tab2|Plain|||True|True; Entry|Other|||True|True", string.Join("; ", pages.Select(page =>
            string.Join("|", page.Name, page.Get(P.Caption), page.Get(P.ToolTipText), page.Get(P.Tag), page.Get(P.Visible), page.Get(P.Enabled)))));
        Assert.AreSame(ComponentClasses.TextBox, Find(import, "Entry").Class);
        Assert.AreEqual((MSFormsImportDiagnosticKind.AcceleratorNotInCaption, "Tabs"), (import.Diagnostics.Single().Kind, import.Diagnostics.Single().Component));
    }

    // What code that is not ported calls the class: a MultiPage of a UserForm was a MultiPage or a TabStrip.
    [TestMethod]
    public void AnUnportedForm_StillNamesItsTabStripAndItsTabs_ByTheirMSFormsClasses()
    {
        var copy = AllControls().Form!.Copy();

        string? Legacy(ComponentInstance component) => FormsPortMap.MSForms.LegacyTypeOf(component)?.LegacyName;
        Assert.AreEqual("TabStrip Tab", $"{Legacy(copy.Find("Tabs")!)} {Legacy(copy.Find("Tabs")!.Contents[0])}");
        Assert.AreEqual("MultiPage Page", $"{Legacy(copy.Find("Pages")!)} {Legacy(copy.Find("Page1")!)}");
    }

    // a ToggleButton is an RDForms.ToggleButton: its size in DIP, the Value "0" it stores as False, its tip as ToolTipText; the sunken edge
    // the format gives it by default is not reported.
    [TestMethod]
    public void AToggleButton_IsAnRDFormsToggleButton()
    {
        var import = AllControls(Site("Switch", s => s with { ControlTipText = "Flip" }));
        var toggle = Find(import, "Switch");

        Assert.AreSame(ComponentClasses.ToggleButton, toggle.Class);
        Assert.AreEqual(36 / 0.75, toggle.Get(P.Width), Delta);
        Assert.AreEqual("Flip", toggle.Get(P.ToolTipText));
        Assert.AreEqual<bool?>(false, toggle.Get(P.TriStateValue));
        Assert.IsEmpty(import.Diagnostics.Where(d => d.Component == "Switch"), string.Join("\n", import.Diagnostics));
    }

    // a SpinButton is an RDForms.SpinButton: its size in DIP, its stored automatic Orientation, its tip as ToolTipText.
    [TestMethod]
    public void ASpinButton_IsAnRDFormsSpinButton()
    {
        var import = AllControls(Site("Spinner", s => s with { ControlTipText = "Step" }));
        var spinner = Find(import, "Spinner");

        Assert.AreSame(ComponentClasses.SpinButton, spinner.Class);
        Assert.AreEqual(25.511811023622048 / 0.75, spinner.Get(P.Height), Delta);
        Assert.AreEqual("Step", spinner.Get(P.ToolTipText));
        Assert.AreEqual(ControlOrientation.Auto, spinner.Get(P.Orientation));
        Assert.IsEmpty(import.Diagnostics.Where(d => d.Component == "Spinner"), string.Join("\n", import.Diagnostics));
    }

    // a ScrollBar is an RDForms.ScrollBar with the Orientation its form stores.
    [TestMethod]
    [DataRow(-1, ControlOrientation.Auto)]
    [DataRow(0, ControlOrientation.Vertical)]
    [DataRow(1, ControlOrientation.Horizontal)]
    public void AScrollBar_KeepsItsOrientation(int stored, ControlOrientation expected)
    {
        var import = AllControls(control => control.Name == "Scroller"
            ? control with { Properties = WithValue(control.Properties, "Orientation", stored) } : control);
        var scroller = Find(import, "Scroller");

        Assert.AreSame(ComponentClasses.ScrollBar, scroller.Class);
        Assert.AreEqual(expected, scroller.Get(P.Orientation));
        Assert.IsEmpty(import.Diagnostics.Where(d => d.Component == "Scroller"), string.Join("\n", import.Diagnostics));
    }

    [TestMethod]
    public void TheDesignerBlocksOwnSettings_AreKept_AndAFormsCaptionIsLiteral()
    {
        var import = MSFormsFormReader.Read(Text("ExampleView.frm"), Bytes("ExampleView.frx"));
        var root = import.Form!.Root;

        Assert.AreEqual("Example & view", root.Get(P.Caption));
        Assert.AreEqual(StartUpPosition.CenterOwner, root.Get(P.StartUpPosition));
        Assert.AreEqual(FormColor.FromRgb(255, 255, 255), root.Get(P.BackColor));
        CollectionAssert.IsSubsetOf(new[] { "ShowModal", "TypeInfoVer" }, root.UnmodelledProperties.Select(p => p.Name).ToArray());
        Assert.AreEqual("CancelButton", root.Get(P.CancelButtonName));
        Assert.AreEqual("Cancel", Find(import, "CancelButton").Get(P.Caption));
        Assert.AreEqual(Appearance.Flat, Find(import, "AmountBox").Get(P.Appearance));
        Assert.AreEqual(6, Find(import, "OptionsFrame").Get(P.Font).Size, Delta);
        CollectionAssert.AreEqual(new[] { "OptionButton1", "OptionButton2" }, Find(import, "OptionsFrame").Contents.Select(c => c.Name).ToArray());
    }

    // The same properties with one value set, as the file would store it, or as its default where it is not stored: the SDK's property
    // bag has no public constructor, so it is made with the two dictionaries its own constructor takes.
    private static MSFormsProperties WithValue(MSFormsProperties properties, string name, object value, bool isStored = true)
    {
        var constructor = typeof(MSFormsProperties).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Public).Single();
        var all = properties.Names.ToDictionary(known => known, known => properties.TryGet(known, out object? held) ? held! : 0);
        var stored = properties.Stored.ToDictionary(known => known.Key, known => known.Value);
        all[name] = value;
        if (isStored)
        {
            stored[name] = value;
        }
        else
        {
            stored.Remove(name);
        }

        var arguments = constructor.GetParameters().Select(parameter => parameter.ParameterType == typeof(MSFormsControlKind) ? properties.Kind
            : (object)(parameter.Name!.Contains("stored", StringComparison.OrdinalIgnoreCase) ? stored : all)).ToArray();
        return (MSFormsProperties)constructor.Invoke(arguments);
    }

    // fmAlignmentLeft, 0, has the caption on the left, so the box on the right.
    [TestMethod]
    public void AStoredCaptionsSide_IsTheBoxsOtherSide()
    {
        var import = AllControls(control => control.Name == "Option1"
            ? control with { Properties = WithValue(control.Properties, "Alignment", 0) } : control);

        Assert.AreEqual(CheckAlign.Right, Find(import, "Option1").Get(P.CheckAlign));
    }

    // a stored PictureSizeMode is read as the model's enum of the same value, with no diagnostic, whichever of its values it is.
    [TestMethod]
    [DataRow("Picture1", "PictureSizeMode", 3, PictureSizeMode.Zoom)]
    public void AStoredPictureSizeMode_IsReadAsTheModelsEnum_WithNoDiagnostic(string name, string property, int stored, object expected)
    {
        var import = AllControls(control => control.Name == name ? control with { Properties = WithValue(control.Properties, property, stored) } : control);

        var instance = Find(import, name);
        Assert.AreEqual(expected, instance.GetBoxed(instance.Class.Property(property)!));
        Assert.IsFalse(import.Diagnostics.Any(d => d.Kind == MSFormsImportDiagnosticKind.ValueNotPorted));
    }

    [TestMethod]
    public void ALiteralAmpersandInACaption_IsDoubled()
    {
        var companion = Patched(Bytes("Resources.frx"), "isn't"u8.ToArray(), "isn&t"u8.ToArray());
        var import = MSFormsFormReader.Read(Text("Resources.frm"), companion);

        Assert.StartsWith("This isn&&t really a form.", Find(import, "InstructionsLabel").Get(P.Caption));
    }

    [TestMethod]
    public void AMetafilePicture_IsKept_AndReportedAsNotDrawn()
    {
        // a placeable metafile's key in place of the bitmap's file header.
        var companion = Patched(Bytes("Resources.frx"), [0x42, 0x4D, 0x36, 0x03, 0x00, 0x00], [0xD7, 0xCD, 0xC6, 0x9A]);
        var import = MSFormsFormReader.Read(Text("Resources.frm"), companion);

        var reported = import.Diagnostics.Single();
        Assert.AreEqual(MSFormsImportDiagnosticKind.MetafilePicture, reported.Kind);
        Assert.AreEqual("ValidationErrorIcon", reported.Component);
        Assert.AreEqual("Picture", reported.Property);
        Assert.IsNotNull(Find(import, "ValidationErrorIcon").Get(P.Picture));
    }

    // a data source is kept as text where the class has the member, and reported with the port's diagnostic: nothing resolves it.
    [TestMethod]
    public void AControlSourceAndARowSource_AreKeptAsText_AndReportedAsUnresolved()
    {
        var import = AllControls(control => Site("Entry", s => s with { ControlSource = "Sheet1!A1" })(
            Site("Items", s => s with { ControlSource = "Sheet1!B1", RowSource = "Sheet1!C1:C9" })(
                Site("Go", s => s with { ControlSource = "Sheet1!D1" })(control))));

        Assert.AreEqual("Sheet1!A1", Find(import, "Entry").Get(P.ControlSource));
        Assert.AreEqual("Sheet1!B1", Find(import, "Items").Get(P.ControlSource));
        Assert.AreEqual("Sheet1!C1:C9", Find(import, "Items").Get(P.RowSource));
        Assert.AreEqual("Sheet1!D1", Find(import, "Go").UnmodelledProperties.Single(p => p.Name == "ControlSource").Text);
        Assert.AreEqual("", Find(import, "Choices").Get(P.RowSource));

        var reported = import.Diagnostics.Where(d => d.Kind == MSFormsImportDiagnosticKind.UnresolvedDataSource).ToList();
        CollectionAssert.AreEqual(new[] { "Entry.ControlSource", "Items.ControlSource", "Items.RowSource", "Go.ControlSource" },
            reported.Select(d => d.Component + "." + d.Property).ToArray());
        Assert.IsTrue(reported.All(d => d.Severity == MSFormsImportSeverity.Warning && d.Port!.Code == "RDC40007"));
        StringAssert.StartsWith(reported[0].Message, "The ControlSource of Entry is kept as text. ");
        StringAssert.EndsWith(reported[0].Message, reported[0].Port!.MessageIn(CultureInfo.CurrentUICulture));
    }

    // each class with a ControlSource keeps it as text, and reports it with the port's diagnostic.
    [TestMethod]
    [DataRow("Entry", DisplayName = "TextBox")]
    [DataRow("Choices", DisplayName = "ComboBox")]
    [DataRow("Items", DisplayName = "ListBox")]
    [DataRow("Toggle1", DisplayName = "CheckBox")]
    [DataRow("Option1", DisplayName = "OptionButton")]
    [DataRow("Switch", DisplayName = "ToggleButton")]
    [DataRow("Spinner", DisplayName = "SpinButton")]
    [DataRow("Scroller", DisplayName = "ScrollBar")]
    public void AControlSource_IsKeptAsText_AndReportedAsUnresolved(string name)
    {
        var import = AllControls(Site(name, s => s with { ControlSource = "Sheet1!A1" }));

        Assert.AreEqual("Sheet1!A1", Find(import, name).Get(P.ControlSource));
        var reported = import.Diagnostics.Single(d => d.Kind == MSFormsImportDiagnosticKind.UnresolvedDataSource);
        Assert.AreEqual(name + ".ControlSource", reported.Component + "." + reported.Property);
        Assert.AreEqual(MSFormsImportSeverity.Warning, reported.Severity);
        Assert.AreEqual("RDC40007", reported.Port!.Code);
    }

    // a ListBox's and a ComboBox's RowSource is kept as text, and reported with the port's diagnostic.
    [TestMethod]
    [DataRow("Items", DisplayName = "ListBox")]
    [DataRow("Choices", DisplayName = "ComboBox")]
    public void ARowSource_IsKeptAsText_AndReportedAsUnresolved(string name)
    {
        var import = AllControls(Site(name, s => s with { RowSource = "Sheet1!C1:C9" }));

        Assert.AreEqual("Sheet1!C1:C9", Find(import, name).Get(P.RowSource));
        var reported = import.Diagnostics.Single(d => d.Kind == MSFormsImportDiagnosticKind.UnresolvedDataSource);
        Assert.AreEqual(name + ".RowSource", reported.Component + "." + reported.Property);
        Assert.AreEqual(MSFormsImportSeverity.Warning, reported.Severity);
        Assert.AreEqual("RDC40007", reported.Port!.Code);
    }

    // a TextBox and a ComboBox keep their text as their Value, as RDForms' do. No fixture's TextBox or ComboBox stores
    // one, so each is given the properties of the CheckBox, which shares their structure ([MS-OFORMS] 2.2.5) and stores its Value.
    [TestMethod]
    [DataRow("Entry", DisplayName = "TextBox")]
    [DataRow("Choices", DisplayName = "ComboBox")]
    public void AValue_IsTheText(string name)
    {
        var checkBox = MSFormsReader.Read(Bytes("AllControls.storage")).Form.DescendantsAndSelf().Single(control => control.Name == "Toggle1");
        Assert.AreEqual("0", checkBox.Properties.Get<string>("Value"));

        var import = AllControls(control => control.Name == name ? control with { Properties = checkBox.Properties } : control);

        var instance = Find(import, name);
        Assert.AreEqual("0", instance.Get(P.TextValue));
        Assert.IsFalse(instance.UnmodelledProperties.Any(p => p.Name == "Value"));
    }

    // MSForms' CommandButton lays its picture out by its PicturePosition, 7 by default. A file that stores none reads as 7, set, so the
    // ported button, given a picture, draws as MSForms' does where a VB6 Graphical button keeps VB6's layout.
    [TestMethod]
    public void ACommandButtonWithNoPicturePosition_ReadsAsAboveCenter_Set_AndDrawsWithMSFormsLayout()
    {
        var go = MSFormsReader.Read(Bytes("AllControls.storage")).Form.DescendantsAndSelf().Single(control => control.Name == "Go");
        Assert.IsFalse(go.Properties.IsStored("PicturePosition"));

        var button = Find(AllControls(), "Go");
        var picture = UI.Run(() =>
        {
            var red = Png(16, 12, [.. Enumerable.Repeat(0xFFFF0000u, 192)]);
            var control = new RDFormsCommandButton(button.Set(P.ButtonStyle, ButtonStyle.Graphical).Set(P.Picture, red));
            var (window, _) = Controls.ControlHost.Show((control, new Rect(0, 0, 200, 93)));
            Dispatcher.UIThread.RunJobs();
            var bounds = control.PictureBounds;
            window.Close();
            return bounds;
        });

        Assert.IsTrue(button.IsSet(P.PicturePosition));
        Assert.AreEqual(PicturePosition.AboveCenter, button.Get(P.PicturePosition));
        Assert.AreEqual(new Size(16, 12), picture?.Size);
    }

    [TestMethod]
    public void AMessage_IsInTheCurrentUICulture()
    {
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("fr-CA");
            var french = AllControls(Site("Entry", s => s with { ControlSource = "Sheet1!A1" }))
                .Diagnostics.Single(d => d.Kind == MSFormsImportDiagnosticKind.UnresolvedDataSource);

            StringAssert.StartsWith(french.Message, "La propriété ControlSource de Entry est conservée sous forme de texte. ");
            StringAssert.EndsWith(french.Message, french.Port!.MessageIn(new CultureInfo("fr-CA")));
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [TestMethod]
    public void ACitedCompanionThatIsMissing_IsReported_AndTheFormHasNoControls()
    {
        var import = MSFormsFormReader.Read(Text("Resources.frm"));

        Assert.AreEqual("Resources", import.Form!.Root.Get(P.Caption));
        Assert.IsEmpty(import.Form.Root.Contents);
        var reported = import.Diagnostics.Single();
        Assert.AreEqual(MSFormsImportDiagnosticKind.MissingCompanion, reported.Kind);
        StringAssert.Contains(reported.Message, "Resources.frx");
    }

    [TestMethod]
    public void AUserFormThatCitesNoCompanion_IsReported()
    {
        var import = MSFormsFormReader.Read(UserForm("UserForm1", "Caption = \"UserForm1\""), [1, 2, 3]);

        Assert.IsNotNull(import.Form);
        Assert.AreEqual(MSFormsImportDiagnosticKind.MissingCompanion, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void DesignerDataThatIsNoStorage_IsReportedAsUnreadable()
    {
        var companion = Patched(Bytes("Resources.frx"), [0xD0, 0xCF, 0x11, 0xE0], [0, 0, 0, 0]);
        var import = MSFormsFormReader.Read(Text("Resources.frm"), companion);

        Assert.IsEmpty(import.Form!.Root.Contents);
        Assert.AreEqual(MSFormsImportDiagnosticKind.UnreadableDesignerData, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    [DataRow("VERSION 5.00\r\nBegin VB.Form Form1 \r\nEnd\r\n")]
    [DataRow("VERSION 5.00\r\nBegin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} \r\nEnd\r\n")]
    public void ADesignerBlockThatIsNoUserForm_HoldsNoForm(string text)
    {
        var import = MSFormsFormReader.Read(text);

        Assert.IsNull(import.Form);
        Assert.AreEqual(MSFormsImportDiagnosticKind.NotAUserForm, import.Diagnostics.Single().Kind);
        Assert.AreEqual(MSFormsImportSeverity.Error, import.Diagnostics.Single().Severity);
    }

    [TestMethod]
    public void AFileWithNoDesignerBlock_HoldsNoForm()
    {
        var import = MSFormsFormReader.Read("Attribute VB_Name = \"Module1\"\r\nOption Explicit\r\n");

        Assert.IsNull(import.Form);
        Assert.AreEqual(MSFormsImportDiagnosticKind.NoDesignerBlock, import.Diagnostics.Single().Kind);
    }

    [TestMethod]
    public void AMalformedLine_IsReportedWithItsNumber_AndLeftOut()
    {
        var import = MSFormsFormReader.Read(UserForm("UserForm1", "Caption = \"UserForm1\"", "this is not a property"));

        var reported = import.Diagnostics.Single(d => d.Kind == MSFormsImportDiagnosticKind.MalformedLine);
        Assert.AreEqual(MSFormsImportSeverity.Warning, reported.Severity);
        StringAssert.StartsWith(reported.Message, "Line 4: ");
        Assert.AreEqual("UserForm1", import.Form!.Root.Get(P.Caption));
    }

    // a ported UserForm is an RDForms.Form, so it takes an Icon, which its window shows.
    [TestMethod]
    public void APortedUserFormsIcon_IsShown()
    {
        var shown = UI.Run(() =>
        {
            var form = MSFormsFormReader.ReadFile(Fixture("Resources.frm")).Form!;
            Assert.AreSame(ComponentClasses.Form, form.Root.Class);
            form.Root.Set(P.Icon, Icon(1, Png(2, 2)));
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var icon = window.Icon;
            window.Close();
            return icon;
        });

        Assert.IsNotNull(shown);
    }

    // Each property a report is about, as Component.Property, in the order reported.
    private static string[] Unmodelled(MSFormsFormImport import) =>
        [.. import.Diagnostics.Where(d => d.Kind == MSFormsImportDiagnosticKind.UnmodelledProperty).Select(d => d.Component + "." + d.Property)];

    private static MSFormsFormImport With(string control, string name, object value, bool isStored = true) =>
        AllControls(c => c.Name == control ? c with { Properties = WithValue(c.Properties, name, value, isStored) } : c);

    // TripleState.frx's form, with one property of one control set as the file would store it.
    private static MSFormsFormImport TripleStateForm(string? control = null, string name = "", object? value = null)
    {
        var assembly = typeof(MSFormsFormReaderTests).Assembly;
        using var stream = assembly.GetManifestResourceStream(
            assembly.GetManifestResourceNames().Single(resource => resource.EndsWith(".TripleState.frx", StringComparison.Ordinal)))!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var design = MSFormsReader.Read(buffer.ToArray());
        return MSFormsFormReader.Read(UserForm("TripleState", "ClientHeight = 3015", "ClientWidth = 4560"),
            control is null ? design : new MSFormsDesign(Changed(design.Form,
                c => c.Name == control ? c with { Properties = WithValue(c.Properties, name, value!) } : c)));
    }

    // The form's file stores TripleState True on CheckBox1, CheckBox3, OptionButton1 and ToggleButton1.
    [TestMethod]
    [DataRow("CheckBox1", true)]
    [DataRow("CheckBox2", false)]
    [DataRow("CheckBox3", true)]
    [DataRow("ToggleButton1", true)]
    [DataRow("ToggleButton2", false)]
    public void TripleState_OfACheckBoxOrAToggleButton_IsImported_WithNoReport(string name, bool expected)
    {
        var import = TripleStateForm();

        Assert.AreEqual(expected, Find(import, name).Get(P.TripleState));
        CollectionAssert.DoesNotContain(Unmodelled(import), name + ".TripleState");
    }

    // Read from the file's own bytes: a ListRows of 8, which the format stores in no form that has it, is the default.
    [TestMethod]
    public void AComboBoxsListRows_IsRead_AndAValueBelowZeroIsReported()
    {
        var five = With("Choices", "ListRows", 5);
        var zero = With("Choices", "ListRows", 0);
        var none = With("Choices", "ListRows", -1);

        Assert.AreEqual(5, Find(five, "Choices").Get(P.ListRows));
        Assert.IsEmpty(five.Diagnostics);
        Assert.AreEqual(0, Find(zero, "Choices").Get(P.ListRows));
        Assert.IsEmpty(zero.Diagnostics);
        Assert.AreEqual(8, Find(none, "Choices").Get(P.ListRows));
        Assert.AreEqual(MSFormsImportDiagnosticKind.InvalidValue, none.Diagnostics.Single().Kind);
    }

    // MSForms draws a sunken control's edge where its BorderStyle is None, as a new TextBox's. Entry is a TextBox, Picture1 an Image.
    [TestMethod]
    [DataRow("Entry", 2, 0, BorderStyle.FixedSingle, DisplayName = "a new TextBox, sunken")]
    [DataRow("Entry", 0, 0, BorderStyle.None, DisplayName = "a flat TextBox with no border")]
    [DataRow("Entry", 0, 1, BorderStyle.FixedSingle, DisplayName = "a flat TextBox with a border")]
    [DataRow("Picture1", 2, 0, BorderStyle.FixedSingle, DisplayName = "a sunken Image")]
    [DataRow("Picture1", 0, 0, BorderStyle.None, DisplayName = "a flat Image with no border")]
    public void ASunkenControl_HasABorder_WhateverItsBorderStyle(string name, int effect, int border, BorderStyle expected)
    {
        var import = AllControls(control => control.Name == name
            ? control with { Properties = WithValue(WithValue(control.Properties, "SpecialEffect", effect), "BorderStyle", border) } : control);

        Assert.AreEqual(expected, Find(import, name).Get(P.BorderStyle));
        Assert.IsEmpty(import.Diagnostics.Where(diagnostic => diagnostic.Component == name));
    }

    // MSForms' default for EnterKeyBehavior is False, stored or not, and RDForms' is True.
    [TestMethod]
    public void ATextBoxsEnterKeyBehaviorAndWordWrap_AreRead_WithNoReport()
    {
        var plain = AllControls(control => control);
        var name = plain.Form!.Controls.First(control => ReferenceEquals(control.Class, ComponentClasses.TextBox)).Name;

        var set = AllControls(control => control.Name == name
            ? control with { Properties = WithValue(WithValue(control.Properties, "EnterKeyBehavior", true), "WordWrap", false) } : control);

        Assert.IsFalse(Find(plain, name).Get(P.EnterKeyBehavior));
        Assert.IsTrue(Find(plain, name).Get(P.WordWrap));
        Assert.IsTrue(Find(set, name).Get(P.EnterKeyBehavior));
        Assert.IsFalse(Find(set, name).Get(P.WordWrap));
        Assert.HasCount(plain.Diagnostics.Count, set.Diagnostics);
    }

    [TestMethod]
    public void AGroupName_IsReadIntoAnOptionButton_WithNoReport()
    {
        var before = TripleStateForm();

        var import = TripleStateForm("OptionButton2", "GroupName", "Size");

        Assert.AreEqual("Size", Find(import, "OptionButton2").Get(P.GroupName));
        Assert.AreEqual("", Find(import, "OptionButton1").Get(P.GroupName));
        Assert.HasCount(before.Diagnostics.Count, import.Diagnostics);
    }

    // An RDForms OptionButton has no TripleState.
    [TestMethod]
    public void TripleStateTrue_OfAnOptionButton_IsReported_AndKept()
    {
        var import = TripleStateForm();

        CollectionAssert.Contains(Unmodelled(import), "OptionButton1.TripleState", string.Join("\n", import.Diagnostics));
        CollectionAssert.DoesNotContain(Unmodelled(import), "OptionButton2.TripleState");
        Assert.IsTrue(Find(import, "OptionButton1").UnmodelledProperties.Any(p => p.Name == "TripleState" && p.Text == "True"));
    }

    // CheckBox3 was saved with Value Null, which the file holds as "2".
    [TestMethod]
    public void ANullCheckBox_IsImportedAsNull_WithNoReport_AndRoundTrips()
    {
        var import = TripleStateForm();

        var check = Find(import, "CheckBox3");
        Assert.IsNull(check.Get(P.TriStateValue));
        Assert.IsEmpty(import.Diagnostics.Where(d => d.Component == "CheckBox3" && d.Property == "Value"), string.Join("\n", import.Diagnostics));
        Assert.IsFalse(check.UnmodelledProperties.Any(p => p.Name == "Value"));
        var again = FormXaml.Read(FormXaml.Write(import.Form!)).Form!;
        Assert.IsNull(again.Components.Single(c => c.Name == "CheckBox3").Get(P.TriStateValue));
    }

    [TestMethod]
    [DataRow("CheckBox1", "1", true)]
    [DataRow("CheckBox1", "", false)]
    [DataRow("ToggleButton1", "2", null)]
    public void AStoredValue_OfACheckBoxOrAToggleButton_IsTrueFalseOrNull(string name, string stored, bool? expected)
    {
        var import = TripleStateForm(name, "Value", stored);

        Assert.AreEqual(expected, Find(import, name).Get(P.TriStateValue));
        Assert.IsEmpty(import.Diagnostics.Where(d => d.Component == name && d.Property == "Value"), string.Join("\n", import.Diagnostics));
    }

    // an OptionButton's Value is a Boolean in RDForms, so a Null is still reported.
    [TestMethod]
    public void ANullOptionButton_IsAnInvalidValue()
    {
        var import = TripleStateForm("OptionButton1", "Value", "2");

        var reported = import.Diagnostics.Single(d => d.Component == "OptionButton1" && d.Property == "Value");
        Assert.AreEqual(MSFormsImportDiagnosticKind.InvalidValue, reported.Kind);
    }

    // Frame2's bar is on the right. The property is set here, so the test does not depend on the SDK reading it from the file.
    [TestMethod]
    [DataRow(0, false)]
    [DataRow(1, true)]
    public void AFramesVerticalScrollBarSide_IsReportedOnlyOnTheLeft(int side, bool isReported)
    {
        var import = TripleStateForm("Frame2", "VerticalScrollBarSide", side);

        Assert.AreEqual(isReported, Unmodelled(import).Contains("Frame2.VerticalScrollBarSide"), string.Join("\n", import.Diagnostics));
    }

    [TestMethod]
    public void TheDesignersVerticalScrollBarSide_IsTheRight()
    {
        Assert.AreEqual(true, MSFormsDesignerDefaults.IsDefault("Frame", "VerticalScrollBarSide", 0));
        Assert.AreEqual(false, MSFormsDesignerDefaults.IsDefault("Frame", "VerticalScrollBarSide", 1));
    }

    [TestMethod]
    public void ExampleView_ReportsThePropertiesRDFormsDoesNotHave()
    {
        var import = MSFormsFormReader.Read(Text("ExampleView.frm"), Bytes("ExampleView.frx"));

        CollectionAssert.AreEquivalent(
            new[] { "OptionsFrame.BorderStyle" },
            Unmodelled(import));
        var reported = import.Diagnostics.Single(d => d.Component == "OptionsFrame");
        Assert.AreEqual(MSFormsImportSeverity.Warning, reported.Severity);
        Assert.AreEqual("The BorderStyle of OptionsFrame, 1, is not in RDForms, so it is kept as text and has no effect.", reported.Message);
        Assert.IsTrue(Find(import, "OptionsFrame").UnmodelledProperties.Any(p => p.Name == "BorderStyle"));
        Assert.AreEqual(BackStyle.Transparent, Find(import, "OptionButton1").Get(P.BackStyle));
    }

    [TestMethod]
    public void TheReportOfAPropertyRDFormsDoesNotHave_IsFrenchInFrench()
    {
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("fr-CA");

            var reported = With("Switch", "Alignment", 0).Diagnostics.Single();

            Assert.AreEqual("La propriété Alignment de Switch, 0, n'existe pas dans RDForms, donc elle est conservée sous forme de texte et n'a aucun effet.",
                reported.Message);
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    // A new ComboBox stores MatchEntry 1 and a new ListBox 0: one that stores none has the file's default, 2, which was set.
    [TestMethod]
    [DataRow("Choices", DisplayName = "ComboBox")]
    [DataRow("Items", DisplayName = "ListBox")]
    public void AMatchEntryOfNone_WhichTheDataDoesNotStore_IsRead(string name)
    {
        var import = With(name, "MatchEntry", 2, isStored: false);

        Assert.AreEqual(MatchEntry.None, Find(import, name).Get(P.MatchEntry));
        Assert.IsEmpty(import.Diagnostics);
    }

    // Go is a CommandButton, Picture1 an Image, Entry a TextBox, Page1 a Page, Switch a ToggleButton, Scroller a ScrollBar.
    [TestMethod]
    [DataRow("Page1", "PictureSizeMode", 0, true, false, DisplayName = "a Page's PictureSizeMode by default")]
    [DataRow("Page1", "PictureSizeMode", 1, true, true, DisplayName = "a Page's stretched picture")]
    [DataRow("Page1", "ScrollWidth", 113.4, false, false, DisplayName = "the logical size a Page does not store")]
    [DataRow("Page1", "ScrollWidth", 200.0, true, true, DisplayName = "a Page's stored ScrollWidth")]
    [DataRow("Scroller", "BackColor", 0x000000FFu, true, true, DisplayName = "a name with no known default, stored")]
    [DataRow("Scroller", "BackColor", 0x8000000Fu, false, false, DisplayName = "a name with no known default, not stored")]
    [DataRow("Entry", "SelectionMargin", true, true, false, DisplayName = "a TextBox's SelectionMargin by default")]
    [DataRow("Entry", "SelectionMargin", false, true, true, DisplayName = "a TextBox with no SelectionMargin")]
    [DataRow("Switch", "Alignment", 1, true, false, DisplayName = "a ToggleButton's Alignment by default")]
    [DataRow("Switch", "Alignment", 0, true, true, DisplayName = "a ToggleButton's caption on the left")]
    [DataRow("Go", "Nonsense", 1, true, false, DisplayName = "a name MSForms does not declare")]
    public void APropertyRDFormsDoesNotHave_IsReported_WhereItsValueIsNotTheDesignersDefault(string name, string property, object value,
        bool isStored, bool reported)
    {
        var import = With(name, property, value, isStored);

        CollectionAssert.AreEqual(reported ? new[] { name + "." + property } : [], Unmodelled(import));
        Assert.AreEqual(reported || isStored, Find(import, name).UnmodelledProperties.Any(p => p.Name == property));
    }

    // MSForms' defaults where RDForms' class has another: a CheckBox wraps its caption, and an Image is opaque, keeps its size and has a flat border.
    [TestMethod]
    public void TheMembersOfAButtonAndAnImage_AreRead_WithMSFormsDefaults_AndRoundTrip()
    {
        var plain = AllControls(control => control);
        var check = plain.Form!.Controls.First(control => ReferenceEquals(control.Class, ComponentClasses.CheckBox)).Name;
        var set = AllControls(control => control.Name switch
        {
            "Go" => control with { Properties = WithValue(WithValue(WithValue(WithValue(control.Properties, "ForeColor", 0x000000FFu), "TakeFocusOnClick", false),
                "WordWrap", true), "BackStyle", 0) },
            "Picture1" => control with { Properties = WithValue(WithValue(WithValue(control.Properties, "SpecialEffect", 6), "BorderStyle", 0), "AutoSize", true) },
            _ when control.Name == check => control with { Properties = WithValue(WithValue(control.Properties, "TextAlign", 3), "Locked", true) },
            _ => control,
        });

        Assert.IsTrue(Find(plain, check).Get(P.WordWrap));
        Assert.IsFalse(Find(plain, "Picture1").Get(P.AutoSize));
        Assert.AreEqual(BackStyle.Opaque, Find(plain, "Picture1").Get(P.BackStyle));
        Assert.AreEqual(Appearance.Flat, Find(plain, "Picture1").Get(P.Appearance));
        foreach (var form in new[] { set.Form!, FormXaml.Read(FormXaml.Write(set.Form!)).Form! })
        {
            var (go, picture, box) = (form.Find("Go")!, form.Find("Picture1")!, form.Find(check)!);
            Assert.AreEqual(FormColor.FromRgb(255, 0, 0), go.Get(P.ForeColor));
            Assert.IsFalse(go.Get(P.TakeFocusOnClick));
            Assert.IsTrue(go.Get(P.WordWrap));
            Assert.AreEqual(BackStyle.Transparent, go.Get(P.BackStyle));
            Assert.AreEqual((Appearance.Bump, BorderStyle.FixedSingle, true), (picture.Get(P.Appearance), picture.Get(P.BorderStyle), picture.Get(P.AutoSize)));
            Assert.AreEqual((TextAlignment.RightJustify, CheckAlign.Left, true), (box.Get(P.Alignment), box.Get(P.CheckAlign), box.Get(P.Locked)));
        }
    }

    [TestMethod]
    public void ACaptionAnAcceleratorAndAPicture_OnAClassWithout_AreReported()
    {
        var picture = MSFormsReader.Read(Bytes("Resources.frx")).Form.DescendantsAndSelf()
            .Single(control => control.Name == "ValidationErrorIcon").Properties.Get<MSFormsPicture>("Picture");

        var import = AllControls(control => control.Name == "Entry"
            ? control with { Properties = WithValue(WithValue(WithValue(control.Properties, "Caption", "Name"), "Accelerator", 'N'), "Picture", picture) }
            : control);

        CollectionAssert.AreEquivalent(new[] { "Entry.Caption", "Entry.Accelerator", "Entry.Picture" }, Unmodelled(import));
    }

    // A ScrollBar has no ToolTipText, a CommandButton no HelpContextID, and a TextBox is no Default button.
    [TestMethod]
    [DataRow("Scroller", "ControlTipText")]
    [DataRow("Go", "HelpContextID")]
    [DataRow("Entry", "Default")]
    public void ASiteSettingAClassLacks_IsReported(string name, string property)
    {
        var import = AllControls(Site(name, site => property switch
        {
            "ControlTipText" => site with { ControlTipText = "Slide" },
            "HelpContextID" => site with { HelpContextId = 7 },
            _ => site with { Default = true },
        }));

        CollectionAssert.AreEqual(new[] { name + "." + property }, Unmodelled(import));
    }

    [TestMethod]
    public void ADesignerBlockLineTheReaderDoesNotRead_IsReportedOnce_ExceptTheVBEsOwnAndShowModal()
    {
        var import = MSFormsFormReader.Read(UserForm("UserForm1", "ShowModal       =   0   'False", "TypeInfoVer     =   12",
            "WhatsThisButton =   -1  'True", "WhatsThisButton =   -1  'True"));

        CollectionAssert.AreEqual(new[] { "UserForm1.WhatsThisButton" }, Unmodelled(import));
        Assert.Contains("The WhatsThisButton of UserForm1, -1, is not", import.Diagnostics
            .Single(d => d.Kind == MSFormsImportDiagnosticKind.UnmodelledProperty).Message);
        CollectionAssert.AreEqual(new[] { "ShowModal", "TypeInfoVer", "WhatsThisButton", "WhatsThisButton" },
            import.Form!.Root.UnmodelledProperties.Select(p => p.Name).ToArray());
    }

    [TestMethod]
    public void ADesignerBlocksTag_IsTheFormsTag()
    {
        var import = MSFormsFormReader.Read(UserForm("UserForm1", "Tag             =   \"main\""));

        Assert.AreEqual("main", import.Form!.Root.Get(P.Tag));
        Assert.IsEmpty(Unmodelled(import));
    }

    [TestMethod]
    [DataRow("Choices", DisplayName = "ComboBox")]
    [DataRow("Items", DisplayName = "ListBox")]
    public void AListsColumns_AreItsColumnsAndTheirMembers(string control)
    {
        var import = AllControls(c => c.Name != control ? c : c with
        {
            Properties = WithValue(WithValue(WithValue(WithValue(c.Properties, "ColumnCount", 3), "ColumnWidths", new double[] { 0, 72, -1 }),
                "BoundColumn", 1), "TextColumn", 2),
        });
        var list = import.Form!.Find(control)!;
        var columns = list.Get(P.Columns);

        Assert.IsEmpty(Unmodelled(import));
        CollectionAssert.AreEqual(new[] { "Column1", "Column2", "Column3" }, columns.Select(column => column.Name).ToArray());
        Assert.AreEqual((0d, 96d), (columns[0].Width, columns[1].Width));
        Assert.AreEqual(Math.Max(96, list.Get(P.Width) - 4 - 96), columns[2].Width, 0.001, "what the others leave, 72 points at least");
        Assert.AreEqual(("Column1", "Column2"), (list.Get(P.ValueMember), list.Get(P.DisplayMember)));
    }

    [TestMethod]
    public void AListWithOneColumn_HasNoColumns()
    {
        var list = AllControls(c => c).Form!.Find("Choices")!;

        Assert.IsFalse(list.IsSet(P.Columns));
        Assert.IsFalse(list.IsSet(P.ValueMember));
    }

    [TestMethod]
    [DataRow("BoundColumn", 0)]
    [DataRow("TextColumn", 0)]
    [DataRow("ColumnCount", -1)]
    public void AColumnNumberRDFormsHasNoEquivalentOf_IsKeptAsText_AndReported(string property, int number)
    {
        var import = With("Choices", property, number);

        CollectionAssert.AreEqual(new[] { "Choices." + property }, Unmodelled(import));
    }

    [TestMethod]
    [DataRow("Caption         =   5", "Caption")]
    [DataRow("StartUpPosition =   9", "StartUpPosition")]
    [DataRow("Tag             =   5", "Tag")]
    public void ADesignerBlockValueThatCannotBeRead_IsAnInvalidValue(string line, string property)
    {
        var import = MSFormsFormReader.Read(UserForm("UserForm1", line));

        var reported = import.Diagnostics.Single(d => d.Property == property);
        Assert.AreEqual(MSFormsImportDiagnosticKind.InvalidValue, reported.Kind);
        Assert.IsEmpty(Unmodelled(import));
    }
}
