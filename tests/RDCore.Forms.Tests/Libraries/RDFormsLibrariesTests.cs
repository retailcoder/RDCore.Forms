using System.Collections.Immutable;
using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.Forms.Tests.Controls;
using RDCore.SDK.Model.Symbols;
using RDCore.SDK.Model.Symbols.Abstract;
using RDCore.SDK.Model.Symbols.VBProject;
using RDCore.SDK.Runtime.Libraries;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Libraries;

// The VB library RDForms describes: VB6.OLB's export, every member of it kept, with what the model adds marked as RD-VBA's.
[TestClass]
public sealed class RDFormsLibrariesTests
{
    // What RDForms adds to VB6.OLB. A member the model gains that VB6.OLB does not declare fails the step test until it is listed here.
    private static readonly string[] Additions =
    [
        "PictureBox.Opacity", "PictureBox.ContextMenu",
        "Label.Picture", "Label.PicturePosition", "Label.BorderColor", "Label.Opacity", "Label.ContextMenu",
        "TextBox.Modified", "TextBox.TextLength", "TextBox.LineCount", "TextBox.ControlSource", "TextBox.WordWrap", "TextBox.EnterKeyBehavior",
        "TextBox.AutoSize", "TextBox.AutoTab", "TextBox.BackStyle", "TextBox.BorderColor", "TextBox.TabKeyBehavior", "TextBox.Opacity",
        "TextBox.ContextMenu",
        "Frame.CausesValidation", "Frame.ScrollBars", "Frame.KeepScrollBarsVisible", "Frame.ScrollHeight", "Frame.ScrollWidth", "Frame.ScrollLeft",
        "Frame.ScrollTop", "Frame.Opacity", "Frame.ContextMenu",
        "CommandButton.PicturePosition", "CommandButton.ForeColor", "CommandButton.AutoSize", "CommandButton.BackStyle", "CommandButton.WordWrap",
        "CommandButton.TakeFocusOnClick", "CommandButton.Locked", "CommandButton.Alignment", "CommandButton.Opacity", "CommandButton.ContextMenu",
        "CheckBox.Modified", "CheckBox.TripleState", "CheckBox.ControlSource", "CheckBox.AutoSize", "CheckBox.BackStyle", "CheckBox.Locked",
        "CheckBox.WordWrap", "CheckBox.Opacity", "CheckBox.ContextMenu",
        "OptionButton.Modified", "OptionButton.ControlSource", "OptionButton.GroupName", "OptionButton.AutoSize", "OptionButton.BackStyle",
        "OptionButton.Locked", "OptionButton.WordWrap", "OptionButton.Opacity", "OptionButton.ContextMenu",
        "ComboBox.Modified", "ComboBox.ItemIcon", "ComboBox.TextLength", "ComboBox.LineCount", "ComboBox.DropDown", "ComboBox.MatchFound",
        "ComboBox.ControlSource", "ComboBox.RowSource", "ComboBox.MatchEntry", "ComboBox.ListRows", "ComboBox.AutoSize", "ComboBox.AutoTab",
        "ComboBox.BackStyle", "ComboBox.BorderColor", "ComboBox.BorderStyle", "ComboBox.ListWidth", "ComboBox.MatchRequired", "ComboBox.MaxLength",
        "ComboBox.Alignment", "ComboBox.Opacity",
        "ListBox.Modified", "ListBox.ItemIcon", "ListBox.ControlSource", "ListBox.RowSource", "ListBox.MatchEntry", "ListBox.BorderStyle",
        "ListBox.BorderColor", "ListBox.Locked", "ListBox.Alignment", "ListBox.Opacity", "ListBox.ContextMenu",
        "HScrollBar.Modified", "HScrollBar.ControlSource", "HScrollBar.Opacity",
        "VScrollBar.Modified", "VScrollBar.ControlSource", "VScrollBar.Opacity",
        "Form.ContextMenu", "Form.InsideBorderStyle", "Form.BorderColor", "Form.ScrollBars", "Form.KeepScrollBarsVisible", "Form.ScrollHeight",
        "Form.ScrollWidth", "Form.ScrollLeft", "Form.ScrollTop",
        "DriveListBox.Modified", "DriveListBox.Opacity",
        "DirListBox.Modified", "DirListBox.Opacity", "DirListBox.ContextMenu",
        "FileListBox.Opacity", "FileListBox.ContextMenu",
        "Menu.CheckOnClick", "Menu.Picture",
        "App.PlatformVersion", "App.ComponentVersion", "App.KeepSystemTheme",
        "Shape.Opacity",
        "Line.Opacity",
        "Image.AutoSize", "Image.BackColor", "Image.BackStyle", "Image.BorderColor", "Image.Opacity", "Image.ContextMenu",
        "Data.Opacity", "Data.ContextMenu",
        "VBControlExtender.Opacity",
    ];

    // The settings of VB6's designer the model holds on a root and VB6.OLB declares no member for: no member of the description.
    private static readonly string[] DesignerSettings =
    [
        "UserControl.Alignable", "UserControl.CanGetFocus", "UserControl.ControlContainer", "UserControl.DataBindingBehavior", "UserControl.DataSourceBehavior",
        "UserControl.DefaultCancel", "UserControl.EditAtDesignTime", "UserControl.ForwardFocus", "UserControl.InvisibleAtRuntime", "UserControl.Public",
        "UserControl.ToolboxBitmap", "UserControl.Windowless", "UserControl.Left", "UserControl.Top", "PropertyPage.Left", "PropertyPage.Top",
    ];

    // The names RDForms gives members of VB6.OLB, and the members of a list that give RDForms' own objects and their values.
    private static readonly string[] RDFormsNames = ["ListBox.SelectedIndex", "ListBox.ItemCount", "ComboBox.SelectedIndex", "ComboBox.ItemCount",
        "DriveListBox.SelectedIndex", "DriveListBox.ItemCount", "DirListBox.SelectedIndex", "DirListBox.ItemCount",
        "FileListBox.SelectedIndex", "FileListBox.ItemCount",
        "ListBox.ItemsSource", "ComboBox.ItemsSource",
        "ListBox.Items", "ListBox.SelectedItem", "ComboBox.Items", "ComboBox.SelectedItem", "ListBox.SelectedValue", "ComboBox.SelectedValue",
        "ListBox.ValueMember", "ListBox.DisplayMember", "ComboBox.ValueMember", "ComboBox.DisplayMember",
        "ComboBox.DropDownStyle", "CommandButton.ButtonStyle", "CheckBox.ButtonStyle", "OptionButton.ButtonStyle",
        "Shape.LineStyle", "Shape.LineWidth", "Line.LineStyle", "Line.LineWidth", "Form.LineWidth", "PictureBox.LineWidth", "UserControl.LineWidth",
        "ListBox.SelectionMode", "FileListBox.SelectionMode", "TextBox.Value", "ComboBox.Value", "ListBox.Value",
        "HScrollBar.Orientation", "VScrollBar.Orientation", "CheckBox.CheckAlign", "OptionButton.CheckAlign", "ListBox.CheckBoxes",
        "Image.PictureSizeMode", "Frame.Controls", "Frame.ActiveControl",
        // RDForms' own: a VB6 form that is not ported has no Theme.
        "Form.Theme"];

    private static LibraryDescription VB()
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("vb", out var vb));
        return vb;
    }

    private static LibraryDescription Exported()
    {
        using var stream = typeof(RDFormsLibraries).Assembly.GetManifestResourceStream("RDCore.Forms.Libraries.VB.json")!;
        using var reader = new StreamReader(stream);
        return LibraryJson.Read(reader.ReadToEnd());
    }

    // A class's members and events as the file states them: a description's arrays compare by reference.
    private static string Json(IEnumerable<MemberDescription> members, IEnumerable<EventDescription> events) =>
        LibraryJson.Write(new LibraryDescription { Name = "L", Classes = [new ClassDescription { Name = "C", Members = [.. members], Events = [.. events] }] });

    [TestMethod]
    public void TheLibraries_AreVBMSComctlLibMSFormsAndRDForms_AndAProjectsReferenceToVB6Olb_FindsVB()
    {
        CollectionAssert.AreEqual(new[] { "VB", "MSComctlLib", "MSForms", "RDForms" }, RDFormsLibraries.Instance.Names.ToArray());
        Assert.IsFalse(RDFormsLibraries.Instance.TryGet("VBRUN", out _));
        Assert.IsTrue(((ILibrarySource)RDFormsLibraries.Instance).TryGetByGuid(Guid.Parse("FCFB3D2E-A0FA-1068-A738-08002B3371B5"), out var vb));
        Assert.AreSame(VB(), vb);
        Assert.AreEqual("6.0", vb.Origin!.Version);
    }

    // MSComctlLib

    private static LibraryDescription CommonControls()
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("mscomctllib", out var library));
        return library;
    }

    private static string EmbeddedText(string name)
    {
        using var stream = typeof(RDFormsLibraries).Assembly.GetManifestResourceStream($"RDCore.Forms.Libraries.{name}.json")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [TestMethod]
    public void AProjectsReferenceToMSComctlOcx_FindsMSComctlLib_TheSameDescriptionEachTime()
    {
        Assert.IsTrue(((ILibrarySource)RDFormsLibraries.Instance).TryGetByGuid(Guid.Parse("831FDD16-0C5C-11D2-A9FC-0000F8754DA1"), out var library));

        Assert.AreSame(CommonControls(), library);
        Assert.AreEqual(("MSComctlLib", "2.0", "MSCOMCTL.OCX"), (library.Name, library.Origin!.Version, library.Origin.File));
        Assert.AreEqual("Microsoft Windows Common Controls 6.0", library.Description);
    }

    [TestMethod]
    public void MSComctlLib_IsTheOcxsExportAsWritten_WithNoAddition()
    {
        var library = CommonControls();

        Assert.AreEqual(LibraryJson.Write(LibraryJson.Read(EmbeddedText("MSComctlLib"))), LibraryJson.Write(library));
        Assert.IsFalse(library.Classes.Any(declared => declared.IsAddition || declared.Members.Any(m => m.IsAddition) || declared.Events.Any(e => e.IsAddition)));
        Assert.AreEqual((32, 42), (library.Classes.Length, library.Enums.Length));
        Assert.AreEqual(new LibraryIdentity("stdole", Guid.Parse("00020430-0000-0000-C000-000000000046"), 2, 0), library.DependsOn.Single());
    }

    // The members the ImageList's run time implements, as MSCOMCTL.OCX declares them.
    [TestMethod]
    [DataRow("ImageList", "ImageHeight ImageWidth MaskColor UseMaskColor ListImages hImageList BackColor Overlay AboutBox")]
    [DataRow("ListImages", "Count ControlDefault Add Clear Item Remove _NewEnum")]
    [DataRow("ListImage", "Index Key Tag Picture Draw ExtractIcon")]
    public void TheImageListsClasses_HaveTheOcxsMembers(string className, string members)
    {
        var declared = CommonControls().Classes.Single(c => c.Name == className);

        Assert.AreEqual(members, string.Join(" ", declared.Members.Select(m => m.Name).Distinct()));
    }

    // The step test for MSComctlLib: a property a running program reaches on the modelled ImageList is the OCX's, of the type it declares,
    // or the extender's. Its ListImages, and what a ListImage has, are the OCX's too, but that a ListImage's Name is the OCX's Key.
    [TestMethod]
    public void EveryMemberAProgramReachesOnTheImageList_IsTheOcxs()
    {
        var classes = CommonControls().Classes;
        var imageList = classes.Single(declared => declared.Name == "ImageList");
        var listImage = classes.Single(declared => declared.Name == "ListImage");
        var extender = VB().Classes.Single(declared => declared.Name == "VBControlExtender");
        var model = ComponentClasses.ImageList;
        var types = new Dictionary<Type, string>
        {
            [typeof(short)] = "Integer", [typeof(bool)] = "Boolean", [typeof(FormColor)] = "Long",
        };
        static Func<MemberDescription, bool> Getter(string name) =>
            member => member.Kind == MemberKind.PropertyGet && string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase);

        foreach (var property in model.Properties.Where(property => !model.IsNotAvailableAtRunTime(property)))
        {
            var declared = imageList.Members.SingleOrDefault(Getter(property.Name));
            if (declared is null)
            {
                Assert.IsTrue(extender.Members.Any(Getter(property.Name)), property.Name);
                continue;
            }

            Assert.AreEqual(declared.Type, types[property.ValueType], property.Name);
        }
        Assert.AreEqual(imageList.Members.Single(Getter("ListImages")).Type, model.Methods.Single(method => method.Name == "ListImages").Value!.TypeName);
        Assert.IsEmpty(model.Events);
        foreach (var member in Own("ListImage").Members.Select(member => member.Name).Distinct())
            Assert.IsTrue(listImage.Members.Any(Getter(member == "Name" ? "Key" : member)), $"ListImage.{member}");
        Assert.IsFalse(classes.Any(declared => declared.IsAddition || declared.Members.Any(member => member.IsAddition)));
    }

    [TestMethod]
    public void EveryMemberVB6OlbDeclares_IsKept_AndIsNoAddition()
    {
        var vb = VB();
        foreach (var exported in Exported().Classes)
        {
            var described = vb.Classes.Single(declared => declared.Name == exported.Name);
            Assert.AreEqual(Json(exported.Members, exported.Events),
                Json(described.Members.Where(member => !member.IsAddition), described.Events.Where(raised => !raised.IsAddition)), exported.Name);
            Assert.IsFalse(described.IsAddition);
        }
        CollectionAssert.AreEqual(Exported().Classes.Select(declared => declared.Name).ToArray(), vb.Classes.Select(declared => declared.Name).ToArray());
        Assert.AreEqual(LibraryJson.Write(Exported() with { Classes = [] }), LibraryJson.Write(vb with { FormatVersion = Exported().FormatVersion, Classes = [] }));
    }

    [TestMethod]
    public void TheAdditions_AreRDFormsList()
        // as text, so that a failure shows the list the library has
        => Assert.AreEqual(string.Join("\n", Additions), string.Join("\n", RDFormsLibraries.Instance.Additions));

    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    [DataRow("DriveListBox")]
    [DataRow("DirListBox")]
    [DataRow("FileListBox")]
    public void AListsNewNames_AreRDFormsOnly_AndVBKeepsItsOwn(string className)
    {
        var own = Own(className);
        var vb = VB().Classes.Single(declared => declared.Name == className);
        MemberKind[] Kinds(string member) => [.. own.Members.Where(candidate => candidate.Name == member).Select(candidate => candidate.Kind)];

        CollectionAssert.AreEqual(new[] { MemberKind.PropertyGet, MemberKind.PropertyLet }, Kinds("SelectedIndex"));
        CollectionAssert.AreEqual(new[] { MemberKind.PropertyGet }, Kinds("ItemCount"));
        Assert.IsFalse(Has(own, "ListIndex"));
        Assert.IsFalse(Has(own, "ListCount"));
        Assert.IsTrue(Has(vb, "ListIndex"));
        Assert.IsTrue(Has(vb, "ListCount"));
        Assert.IsFalse(Has(vb, "SelectedIndex"));
        Assert.IsFalse(Has(vb, "ItemCount"));
    }

    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void AListsItemsAndSelectedItem_AreReadOnlyObjectsOfRDForms_AndNoMemberOfVBs(string className)
    {
        (MemberKind, string?)[] Accessors(string member) => [.. Own(className).Members.Where(m => m.Name == member).Select(m => (m.Kind, m.Type))];
        var vb = VB().Classes.Single(declared => declared.Name == className);

        CollectionAssert.AreEqual(new (MemberKind, string?)[] { (MemberKind.PropertyGet, "ListItems") }, Accessors("Items"));
        CollectionAssert.AreEqual(new (MemberKind, string?)[] { (MemberKind.PropertyGet, "ListItem") }, Accessors("SelectedItem"));
        Assert.IsFalse(Has(vb, "Items"));
        Assert.IsFalse(Has(vb, "SelectedItem"));
    }

    // One shape on both controls, the model's: MSForms' Value of a ListBox, which ports to it, takes its Let's value by reference.
    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void AListsSelectedValue_IsAVariantReadAndLet_AndNoMemberOfVBs(string className)
    {
        CollectionAssert.AreEqual(new (MemberKind, string?, int?)[] { (MemberKind.PropertyGet, "Variant", null), (MemberKind.PropertyLet, "Variant", null) },
            Own(className).Members.Where(member => member.Name == "SelectedValue")
                .Select(member => (member.Kind, member.Type ?? member.Parameters.Single().Type, member.DispId)).ToArray());
        Assert.IsTrue(Own(className).Members.Single(member => member is { Name: "SelectedValue", Kind: MemberKind.PropertyLet }).Parameters.Single().IsByVal);
        Assert.IsFalse(Has(VB().Classes.Single(declared => declared.Name == className), "SelectedValue"));
    }

    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void AListsItemsSource_IsADataGridsOwn_AndNoMemberOfVBs(string className)
    {
        string[] AccessorsOf(ClassDescription declared) => [.. declared.Members.Where(member => member.Name == "ItemsSource")
            .Select(member => $"{member.Kind} {member.Type ?? member.Parameters.Single().Type}")];

        CollectionAssert.AreEqual(new[] { "PropertyGet Variant", "PropertyLet Variant", "PropertySet Variant" }, AccessorsOf(Own(className)));
        Assert.IsEmpty(AccessorsOf(VB().Classes.Single(declared => declared.Name == className)));
    }

    // Each accessor as "Name kind type @dispatch identifier"; a Let's or a Set's type is the one it takes.
    [TestMethod]
    [DataRow("ListItems", "Count PropertyGet Long, Item PropertyGet ListItem @0, _NewEnum PropertyGet Object @-4")]
    [DataRow("ListItem", "Text PropertyGet String, Value PropertyGet Variant, Value PropertyLet Variant, Name PropertyGet String, Name PropertyLet String, Tag PropertyGet String, Tag PropertyLet String, "
        + "Icon PropertyGet stdole.StdPicture, Icon PropertyLet stdole.StdPicture, Icon PropertySet stdole.StdPicture, Index PropertyGet Long")]
    [DataRow("StatusBarItem", "Name PropertyGet String, Name PropertyLet String, Tag PropertyGet String, Tag PropertyLet String, "
        + "Caption PropertyGet String, Caption PropertyLet String, ToolTipText PropertyGet String, ToolTipText PropertyLet String, "
        + "Enabled PropertyGet Boolean, Enabled PropertyLet Boolean, Visible PropertyGet Boolean, Visible PropertyLet Boolean, "
        + "Width PropertyGet Double, Width PropertyLet Double, AutoSize PropertyGet Boolean, AutoSize PropertyLet Boolean, "
        + "Spring PropertyGet Boolean, Spring PropertyLet Boolean, Alignment PropertyGet Integer, Alignment PropertyLet Integer, "
        + "Icon PropertyGet stdole.StdPicture, Icon PropertyLet stdole.StdPicture, Icon PropertySet stdole.StdPicture, Index PropertyGet Long")]
    [DataRow("ListImage", "Name PropertyGet String, Name PropertyLet String, Tag PropertyGet String, Tag PropertyLet String, "
        + "Picture PropertyGet stdole.StdPicture, Picture PropertyLet stdole.StdPicture, Picture PropertySet stdole.StdPicture, Index PropertyGet Long")]
    [DataRow("Tab", "Name PropertyGet String, Name PropertyLet String, Tag PropertyGet String, Tag PropertyLet String, "
        + "Caption PropertyGet String, Caption PropertyLet String, ToolTipText PropertyGet String, ToolTipText PropertyLet String, "
        + "Enabled PropertyGet Boolean, Enabled PropertyLet Boolean, Visible PropertyGet Boolean, Visible PropertyLet Boolean, "
        + "Index PropertyGet Long, Index PropertyLet Long")]
    public void AnItemsClass_HasTheMembersAProgramReaches(string className, string expected)
        => Assert.AreEqual(expected, string.Join(", ", Own(className).Members.Select(member =>
            $"{member.Name} {member.Kind} {(member.Kind == MemberKind.PropertyGet ? member.Type : member.Parameters.Single().Type)}"
            + (member.DispId is { } id ? $" @{id}" : ""))));

    // Each member as "Name(parameters) type", an optional parameter in brackets.
    [TestMethod]
    public void AStatusBarsItems_AreAddedAndRemovedByAProgram_AndItsItemClickTakesOneByVal()
    {
        var members = Own("StatusBarItems").Members.Select(member =>
            $"{member.Name}({string.Join(", ", member.Parameters.Select(p => p.IsOptional ? $"[{p.Name}]" : p.Name))}) {member.Type}".TrimEnd());
        var bar = Own("StatusBar");
        var item = bar.Events.Single(raised => raised.Name == "ItemClick").Parameters.Single();

        Assert.AreEqual("Count() Long; Item(Index) StatusBarItem; _NewEnum() Object; Add([Name], [Caption], [Index]) StatusBarItem; Remove(Index); Clear()",
            string.Join("; ", members));
        Assert.AreEqual("StatusBarItems", bar.Members.Single(member => member.Name == "Items").Type);
        Assert.AreEqual(("Item", "RDForms.StatusBarItem", true), (item.Name, item.Type, item.IsByVal));
        Assert.IsFalse(bar.Events.Single(raised => raised.Name == "DblClick").Parameters.Single().IsByVal);
    }

    // Each member as "Name kind(parameters) type", an optional parameter in brackets.
    [TestMethod]
    [DataRow("TreeItems", "Count PropertyGet() Long, Item PropertyGet(Index) TreeItem, _NewEnum PropertyGet() Object, Add Method([Name] [Text] [Index]) TreeItem, "
        + "Remove Method(Index), Clear Method()")]
    [DataRow("Tabs", "Count PropertyGet() Long, Item PropertyGet(Index) Tab, _NewEnum PropertyGet() Object, Add Method([Name] [Caption] [Index]) Tab, "
        + "Remove Method(Index), Clear Method()")]
    [DataRow("TreeItem", "Name PropertyGet() String, Name PropertyLet(Value), Tag PropertyGet() String, Tag PropertyLet(Value), Text PropertyGet() String, Text PropertyLet(Value), "
        + "Value PropertyGet() Variant, Value PropertyLet(Value), Expanded PropertyGet() Boolean, Expanded PropertyLet(Value), Items PropertyGet() TreeItems, "
        + "Parent PropertyGet() TreeItem, FullPath PropertyGet() String, EnsureVisible Method(), Index PropertyGet() Long")]
    public void ATreesOrATabStripsItems_HaveTheMembersAProgramReaches(string className, string expected) =>
        Assert.AreEqual(expected, string.Join(", ", Own(className).Members.Select(Shape)));

    [TestMethod]
    public void ATreeView_GivesItsItems_FindsOne_AndItsSelectedItemIsSet()
    {
        var tree = Own("TreeView");
        var item = tree.Events.Single(raised => raised.Name == "ItemClick").Parameters.Single();

        Assert.AreEqual("Items PropertyGet() TreeItems", string.Join(", ", tree.Members.Where(member => member.Name == "Items").Select(Shape)));
        Assert.AreEqual("FindItem Method(Name) TreeItem", string.Join(", ", tree.Members.Where(member => member.Name == "FindItem").Select(Shape)));
        Assert.AreEqual("PropertyGet PropertySet", string.Join(" ", tree.Members.Where(member => member.Name == "SelectedItem").Select(member => member.Kind)));
        Assert.AreEqual(("Item", "RDForms.TreeItem", true), (item.Name, item.Type, item.IsByVal));
    }

    private static string Shape(MemberDescription member) =>
        $"{member.Name} {member.Kind}({string.Join(" ", member.Parameters.Select(p => p.IsOptional ? $"[{p.Name}]" : p.Name))}) {member.Type}".TrimEnd();

    [TestMethod]
    public void AnImageListsListImages_AreAddedAndRemovedByAProgram_AndReadOnly()
    {
        var members = Own("ListImages").Members.Select(member =>
            $"{member.Name}({string.Join(", ", member.Parameters.Select(p => p.IsOptional ? $"[{p.Name}]" : p.Name))}) {member.Type}".TrimEnd());
        var listImages = Own("ImageList").Members.Single(member => member.Name == "ListImages");

        Assert.AreEqual("Count() Long; Item(Index) ListImage; _NewEnum() Object; Add([Name], [Picture], [Index]) ListImage; Remove(Index); Clear()",
            string.Join("; ", members));
        Assert.AreEqual((MemberKind.PropertyGet, "ListImages"), (listImages.Kind, listImages.Type));
    }

    // RDForms names a Style for what it styles: its class has the new name only, with VB's type, and VB's class keeps Style and gains nothing.
    [TestMethod]
    [DataRow("ComboBox", "DropDownStyle")]
    [DataRow("CommandButton", "ButtonStyle")]
    [DataRow("CheckBox", "ButtonStyle")]
    [DataRow("OptionButton", "ButtonStyle")]
    public void AStylesNewName_IsRDFormsOnly_AndVBKeepsStyle(string className, string name)
    {
        var own = Own(className);
        var vb = VB().Classes.Single(declared => declared.Name == className);

        Assert.AreEqual("Integer", own.Members.Single(candidate => candidate.Name == name && candidate.Kind == MemberKind.PropertyGet).Type);
        Assert.IsFalse(Has(own, "Style"));
        Assert.IsTrue(Has(vb, "Style"));
        Assert.IsFalse(Has(vb, name));
    }

    // A box's side, a line's style and width and a list's selection mode, as AStylesNewName has a Style.
    // CheckAlign is VB's Integer: MSForms' fmAlignment, whose numbers are the opposite, is not its type. RDForms has an Alignment of
    // these two as well: the side of their caption.
    [TestMethod]
    [DataRow("CheckBox", "Alignment", "CheckAlign")]
    [DataRow("OptionButton", "Alignment", "CheckAlign")]
    [DataRow("Shape", "BorderStyle", "LineStyle")]
    [DataRow("Shape", "BorderWidth", "LineWidth")]
    [DataRow("Line", "BorderStyle", "LineStyle")]
    [DataRow("Line", "BorderWidth", "LineWidth")]
    [DataRow("Form", "DrawWidth", "LineWidth")]
    [DataRow("PictureBox", "DrawWidth", "LineWidth")]
    [DataRow("UserControl", "DrawWidth", "LineWidth")]
    [DataRow("ListBox", "MultiSelect", "SelectionMode")]
    [DataRow("FileListBox", "MultiSelect", "SelectionMode")]
    public void ALinesAndAListsNewName_IsRDFormsOnly_AndVBKeepsItsOwn(string className, string former, string name)
    {
        var own = Own(className);
        var vb = VB().Classes.Single(declared => declared.Name == className);

        Assert.AreEqual("Integer", own.Members.Single(candidate => candidate.Name == name && candidate.Kind == MemberKind.PropertyGet).Type);
        Assert.AreEqual(className is "CheckBox" or "OptionButton", Has(own, former));
        Assert.IsTrue(Has(vb, former));
        Assert.IsFalse(Has(vb, name));
    }

    [TestMethod]
    [DataRow("Form")]
    [DataRow("Frame")]
    public void AContainersScroll_IsViewScroll(string className)
    {
        var events = Own(className).Events.Select(raised => raised.Name).ToList();

        CollectionAssert.Contains(events, "ViewScroll");
        CollectionAssert.DoesNotContain(events, "Scroll");
    }

    [TestMethod]
    [DataRow("MultiPage")]
    [DataRow("TabStrip")]
    public void ATabControls_StyleAndValue_AreTabStyleAndSelectedIndex(string className)
    {
        var own = Own(className);
        (MemberKind, string?)[] Accessors(string member) => [.. own.Members.Where(candidate => candidate.Name == member)
            .Select(candidate => (candidate.Kind, candidate.Kind == MemberKind.PropertyGet ? candidate.Type : candidate.Parameters.Single().Type))];

        CollectionAssert.AreEqual(new (MemberKind, string?)[] { (MemberKind.PropertyGet, "Long"), (MemberKind.PropertyLet, "Long") }, Accessors("SelectedIndex"));
        CollectionAssert.AreEqual(new (MemberKind, string?)[] { (MemberKind.PropertyGet, "fmTabStyle"), (MemberKind.PropertyLet, "fmTabStyle") }, Accessors("TabStyle"));
        Assert.IsFalse(Has(own, "Value"));
        Assert.IsFalse(Has(own, "Style"));
    }

    [TestMethod]
    public void AScrollBar_IsOneClassOfRDForms_WithAnOrientation_AndVBKeepsItsTwoWithNone()
    {
        var own = Own("ScrollBar");

        Assert.IsFalse(RDForms().Classes.Any(declared => declared.Name is "HScrollBar" or "VScrollBar"));
        CollectionAssert.AreEqual(new[] { (MemberKind.PropertyGet, "fmOrientation"), (MemberKind.PropertyLet, "fmOrientation") },
            own.Members.Where(member => member.Name == "Orientation")
                .Select(member => (member.Kind, member.Kind == MemberKind.PropertyGet ? member.Type! : member.Parameters.Single().Type!)).ToArray());
        Assert.AreEqual("Integer", own.Members.Single(member => member.Name == "Value" && member.Kind == MemberKind.PropertyGet).Type);
        Assert.AreEqual("Provides a scroll bar, horizontal or vertical by its Orientation.", own.Description);
        foreach (var name in new[] { "HScrollBar", "VScrollBar" })
            Assert.IsFalse(Has(VB().Classes.Single(declared => declared.Name == name), "Orientation"), name);
    }

    // A control of RDForms has Anchor, Margin, Dock, GridRow and GridColumn where it has a place, and no Align. VB's controls have none of them.
    [TestMethod]
    public void AControlThatHasAPlace_HasWhatLaysItOut_InRDFormsAlone()
    {
        static string Declared(ClassDescription declared, string name) => string.Join(", ", declared.Members.Where(member => member.Name == name)
            .Select(member => $"{member.Kind} {member.Type ?? member.Parameters.Single().Type}"));

        foreach (var name in new[] { "PictureBox", "StatusBar", "Label", "Frame", "Timer", "Line", "Page", "Menu", "Form", "MDIForm" })
        {
            var hasPlace = name is "PictureBox" or "StatusBar" or "Label" or "Frame";
            Assert.AreEqual(hasPlace ? "PropertyGet AnchorConstants, PropertyLet AnchorConstants" : "", Declared(Own(name), "Anchor"), name);
            Assert.AreEqual(hasPlace ? "PropertyGet Margin, PropertyLet Variant" : "", Declared(Own(name), "Margin"), name);
            Assert.AreEqual(hasPlace ? "PropertyGet DockConstants, PropertyLet DockConstants" : "", Declared(Own(name), "Dock"), name);
            foreach (var limit in Limits)
                Assert.AreEqual(name == "Form" ? "PropertyGet Double, PropertyLet Double" : "", Declared(Own(name), limit), $"{name}.{limit}");
            foreach (var cell in new[] { "GridRow", "GridColumn" })
                Assert.AreEqual(hasPlace ? "PropertyGet Integer, PropertyLet Integer" : "", Declared(Own(name), cell), name);
        }
        Assert.IsFalse(VB().Classes.Single(declared => declared.Name == "Form").Members.Any(member => Limits.Contains(member.Name)));
        Assert.IsFalse(RDForms().Classes.Any(declared => declared.Members.Any(member => member.Name == "Align")));
        foreach (var name in new[] { "PictureBox", "Data" })
            Assert.AreEqual("PropertyGet Integer, PropertyLet Integer", Declared(VB().Classes.Single(declared => declared.Name == name), "Align"), name);
        // The library's own list of SQL words, a hidden class, has Left and Column among them.
        var placed = VB().Classes.Where(declared => !declared.Name.StartsWith('_') && declared.Members.Any(member => member.Name == "Left")).ToList();
        Assert.IsNotEmpty(placed);
        Assert.IsFalse(placed.Any(declared => declared.Members.Any(member => Layout.Contains(member.Name))));
        Assert.AreEqual("AnchorNone 0, AnchorLeft 1, AnchorTop 2, AnchorRight 4, AnchorBottom 8", Constants("AnchorConstants"));
        Assert.AreEqual("DockNone 0, DockTop 1, DockBottom 2, DockLeft 3, DockRight 4", Constants("DockConstants"));
        Assert.AreEqual("PropertyGet String, PropertyLet String", Declared(Own("Margin"), "Text"));
        Assert.IsTrue(Own("Margin").Members.All(member => (member.DispId == 0) == (member.Name == "Text")));

        static string Constants(string name) =>
            string.Join(", ", RDForms().Enums.Single(declared => declared.Name == name).Members.Select(member => $"{member.Name} {member.Value}"));
    }

    private static readonly string[] Layout = ["Anchor", "Margin", "Dock", "GridRow", "GridColumn", "DefaultButtonName", "CancelButtonName"];
    private static readonly string[] Limits = ["MinWidth", "MinHeight", "MaxWidth", "MaxHeight"];

    // RDForms names a form's two buttons on the form, and its CommandButton has neither of VB's two members. VB keeps them.
    [TestMethod]
    public void TheDefaultAndTheCancelButton_AreNamedOnAnRDFormsForm_AndOnEachButtonInVB()
    {
        static string[] Names(LibraryDescription library, string name) =>
            [.. library.Classes.Single(declared => declared.Name == name).Members.Select(member => member.Name)
                .Where(member => member is "Default" or "Cancel" or "DefaultButtonName" or "CancelButtonName").Distinct().Order()];

        CollectionAssert.AreEqual(Array.Empty<string>(), Names(RDForms(), "CommandButton"));
        CollectionAssert.AreEqual(new[] { "CancelButtonName", "DefaultButtonName" }, Names(RDForms(), "Form"));
        CollectionAssert.AreEqual(new[] { "Cancel", "Default" }, Names(VB(), "CommandButton"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Names(VB(), "Form"));
    }

    // The step test: a member a running program reaches on a modelled class is in the description, an addition where VB6.OLB lacks it.
    // A name RDForms renames a member of VB6.OLB to is not one: a Visual Basic 6.0 form has the old name. Nor is what lays out a form of RDForms.
    [TestMethod]
    public void EveryMemberAProgramReaches_IsDescribed()
    {
        var vb = VB();
        var exported = Exported();
        var extender = UserControlClasses.Of(new FormDefinition(new ComponentInstance(ComponentClasses.UserControl, "UserControl1")
            .Set(P.CanGetFocus, true).Set(P.DefaultCancel, true).Set(P.Alignable, true)), "Project1");
        // the model's classes that VB6's port map names a class of VB6.OLB for
        var ported = FormsPortMap.VB6.Types.Where(port => port is { Kind: TypePortKind.Class, LegacyLibrary: "VB" })
            .Select(port => (port.LegacyName, Modelled: ComponentClasses.ByTypeName(port.RDFormsName)))
            .Where(pair => pair.Modelled is not null)
            .Select(pair => (pair.LegacyName, pair.Modelled!));
        foreach (var (name, modelled) in ported.Append(("VBControlExtender", extender)))
        {
            var described = vb.Classes.Single(declared => declared.Name == name);
            var declaredByVB6 = exported.Classes.Single(declared => declared.Name == name);
            var reached = modelled.Properties.Where(property => !modelled.IsNotAvailableAtRunTime(property)).Select(property => property.Name)
                .Concat(modelled.Methods.Select(method => method.Name));
            foreach (var member in reached.Where(member => !DesignerSettings.Contains($"{name}.{member}") && !RDFormsNames.Contains($"{name}.{member}")
                && !Layout.Contains(member) && !Limits.Contains(member)))
            {
                var found = described.Members.Where(candidate => string.Equals(candidate.Name, member, StringComparison.OrdinalIgnoreCase)).ToList();
                Assert.IsNotEmpty(found, $"{name}.{member}");
                var inVB6 = declaredByVB6.Members.Any(candidate => string.Equals(candidate.Name, member, StringComparison.OrdinalIgnoreCase));
                Assert.IsTrue(found.All(candidate => candidate.IsAddition != inVB6), $"{name}.{member}");
            }
            // A VB6 form that is not ported hears VB6.OLB's events only: the description declares those, and adds none.
            CollectionAssert.AreEqual(declaredByVB6.Events.Select(raised => raised.Name).ToList(), described.Events.Select(raised => raised.Name).ToList(), name);
            // An added method or window property takes the arguments the window takes, and only a window property has accessors.
            foreach (var method in modelled.Methods)
            {
                var accessors = described.Members.Where(candidate => candidate.IsAddition && string.Equals(candidate.Name, method.Name, StringComparison.OrdinalIgnoreCase));
                foreach (var accessor in accessors)
                {
                    var arguments = accessor.Kind is MemberKind.PropertyLet or MemberKind.PropertySet ? accessor.Parameters.Length - 1 : accessor.Parameters.Length;
                    Assert.AreEqual(method.Parameters.Count, arguments, $"{name}.{method.Name} {accessor.Kind}");
                    Assert.AreEqual(method.Value is null, accessor.Kind == MemberKind.Method, $"{name}.{method.Name} {accessor.Kind}");
                }
            }
        }
    }

    // They are MSForms', which a VB6 form's Frame does not have.
    [TestMethod]
    public void AFramesControlsAndActiveControl_AreRDForms_AndNotVBs()
    {
        string Of(ClassDescription frame) => string.Join(" ", frame.Members.Select(member => member.Name).Distinct()
            .Where(name => name is "Controls" or "ActiveControl").Order(StringComparer.Ordinal));

        Assert.AreEqual("ActiveControl Controls", Of(Own("Frame")));
        Assert.AreEqual("", Of(VB().Classes.Single(declared => declared.Name == "Frame")));
    }

    [TestMethod]
    public void AppsVersions_AreReadOnlyStrings_TheComponentsByItsName()
    {
        var app = VB().Classes.Single(declared => declared.Name == "App");

        var platform = app.Members.Single(member => member.Name == "PlatformVersion");
        var component = app.Members.Single(member => member.Name == "ComponentVersion");

        Assert.AreEqual((MemberKind.PropertyGet, "String", 0, true), (platform.Kind, platform.Type, platform.Parameters.Length, platform.IsAddition));
        Assert.AreEqual((MemberKind.PropertyGet, "String", true), (component.Kind, component.Type, component.IsAddition));
        var name = component.Parameters.Single();
        Assert.AreEqual(("Name", "String", true, false), (name.Name, name.Type, name.IsByVal, name.IsOptional));
    }

    [TestMethod]
    public void AppsKeepSystemTheme_IsABooleanAProgramReadsAndWrites()
    {
        var app = VB().Classes.Single(declared => declared.Name == "App");

        var accessors = app.Members.Where(member => member.Name == "KeepSystemTheme").ToArray();

        CollectionAssert.AreEqual(new[] { MemberKind.PropertyGet, MemberKind.PropertyLet }, accessors.Select(member => member.Kind).ToArray());
        Assert.IsTrue(accessors.All(member => member.IsAddition));
        Assert.AreEqual("Boolean", accessors[0].Type);
        var value = accessors[1].Parameters.Single();
        Assert.AreEqual(("Boolean", true), (value.Type, value.IsByVal));
    }

    [TestMethod]
    public void AnAddition_TakesTheTypeAndAccessorsOfVB6OlbsMemberOfItsName_OrTheModels()
    {
        var label = VB().Classes.Single(declared => declared.Name == "Label");
        var pictureBox = VB().Classes.Single(declared => declared.Name == "PictureBox");

        CollectionAssert.AreEqual(pictureBox.Members.Where(member => member.Name == "Picture").Select(member => (member.Kind, member.Type)).ToArray(),
            label.Members.Where(member => member.Name == "Picture").Select(member => (member.Kind, member.Type)).ToArray());
        var opacity = label.Members.Where(member => member.Name == "Opacity").ToArray();
        CollectionAssert.AreEqual(new[] { MemberKind.PropertyGet, MemberKind.PropertyLet }, opacity.Select(member => member.Kind).ToArray());
        Assert.AreEqual("Double", opacity[0].Type);
        Assert.AreEqual("Double", opacity[1].Parameters.Single().Type);
        Assert.IsTrue(opacity[1].Parameters.Single().IsByVal);
    }

    // ItemIcon(Index), the window's, is a picture as VB6's Picture is: a stdole.StdPicture read, let and set, after the item's index, as ItemData's.
    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void ItemIcon_IsAnItemsPicture_ByItsIndex_WithTheAccessorsOfVB6sPicture(string type)
    {
        var described = VB().Classes.Single(declared => declared.Name == type);
        var picture = VB().Classes.Single(declared => declared.Name == "PictureBox").Members.Where(member => member.Name == "Picture").ToArray();

        var itemIcon = described.Members.Where(member => member.Name == "ItemIcon").ToArray();

        CollectionAssert.AreEqual(picture.Select(member => (member.Kind, member.Type)).ToArray(), itemIcon.Select(member => (member.Kind, member.Type)).ToArray());
        Assert.IsTrue(itemIcon.All(member => member.IsAddition));
        foreach (var accessor in itemIcon)
        {
            Assert.AreEqual("Index Integer", $"{accessor.Parameters[0].Name} {accessor.Parameters[0].Type}", $"{accessor.Kind}");
            var value = picture.Single(member => member.Kind == accessor.Kind).Parameters;
            CollectionAssert.AreEqual(value.Select(parameter => parameter.Type).ToArray(), accessor.Parameters.Skip(1).Select(parameter => parameter.Type).ToArray(), $"{accessor.Kind}");
        }
    }

    [TestMethod]
    public void WhatAProgramCannotReach_IsNoAddition()
    {
        var classes = VB().Classes;
        bool Has(string type, string member) => classes.Single(declared => declared.Name == type).Members.Any(candidate => candidate.Name == member);

        foreach (var setting in DesignerSettings)
            Assert.IsFalse(Has(setting.Split('.')[0], setting.Split('.')[1]), setting);
        Assert.IsFalse(Has("MDIForm", "Refresh"));
        Assert.IsFalse(Has("Menu", "Shortcut"));
    }

    [TestMethod]
    public void TheDescription_WritesItsAdditions_AndReadsBackTheSame()
    {
        var vb = VB();
        var written = LibraryJson.Write(vb);

        Assert.AreEqual(vb.Classes.Sum(declared => declared.Members.Count(member => member.IsAddition) + declared.Events.Count(raised => raised.IsAddition)),
            written.Split("\"isAddition\"").Length - 1);
        var label = vb.Classes.Single(declared => declared.Name == "Label");
        var read = LibraryJson.Read(written).Classes.Single(declared => declared.Name == "Label");
        Assert.AreEqual(Json(label.Members, label.Events), Json(read.Members, read.Events));
    }

    [TestMethod]
    public void AnAdditionsSymbol_IsALibraryAddition()
    {
        var symbols = new LibrarySymbolReader(new Uri("file:///c:/ws/"), true).Read([VB()]).ToArray();
        var label = symbols.OfType<VBClassModuleSymbol>().Single(declared => declared.Name == "Label");

        Assert.IsTrue(label.Members.Where(member => member.Name == "Opacity").All(member => member.GetProperty(SymbolProperties.LibraryAddition)));
        Assert.IsFalse(label.Members.Where(member => member.Name == "Caption").Any(member => member.GetProperty(SymbolProperties.LibraryAddition)));
    }

    // RDForms

    private static LibraryDescription RDForms()
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("rdforms", out var library));
        return library;
    }

    private static readonly string[] Intrinsic =
        ["Boolean", "Byte", "Integer", "Long", "LongLong", "LongPtr", "Single", "Double", "Currency", "Date", "String", "Variant", "Object", "OLE_COLOR"];

    private static LibraryDescription MSForms()
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("msforms", out var library));
        return library;
    }

    private static ClassDescription Own(string name) => RDForms().Classes.Single(declared => declared.Name == name);

    // Me.TextWidth("x") and ScaleX(1, vbTwips), in a VB6 form's code and an RDForms form's: what the library declares is what the window takes.
    [TestMethod]
    [DataRow("Form")]
    [DataRow("PictureBox")]
    public void AMeasureAndAConversion_AreDeclaredAsTheWindowTakesThem_AndGiveASingle(string name)
    {
        var modelled = ComponentClasses.ByTypeName($"RDForms.{name}")!;
        foreach (var declared in new[] { VB().Classes.Single(candidate => candidate.Name == name), Own(name) })
        {
            foreach (var member in new[] { "TextWidth", "TextHeight", "ScaleX", "ScaleY" })
            {
                var method = modelled.Method(member);
                Assert.IsNotNull(method, member);
                var described = declared.Members.Single(candidate => candidate.Name == member);
                Assert.AreEqual((MemberKind.Method, "Single"), (described.Kind, described.Type), member);
                CollectionAssert.AreEqual(method.Parameters.Select(parameter => (parameter.Name, parameter.TypeName, parameter.IsOptional)).ToList(),
                    described.Parameters.Select(parameter => (parameter.Name, parameter.Type, parameter.IsOptional)).ToList(), member);
            }
        }
    }

    // Me.ActiveControl and Text1.Parent, in a VB6 form's code and an RDForms form's: a member the window answers is declared as it answers it.
    [TestMethod]
    [DataRow("Form", "ActiveControl")]
    [DataRow("Form", "Count")]
    [DataRow("Form", "ValidateControls")]
    [DataRow("Form", "ZOrder")]
    [DataRow("TextBox", "Parent")]
    [DataRow("Timer", "Parent")]
    [DataRow("Menu", "Parent")]
    public void AFormsOwnMember_IsDeclaredAsTheWindowAnswersIt(string name, string member)
    {
        var method = ComponentClasses.ByTypeName($"RDForms.{name}")!.Method(member);
        Assert.IsNotNull(method);
        foreach (var declared in new[] { VB().Classes.Single(candidate => candidate.Name == name), Own(name) })
        {
            var described = declared.Members.Single(candidate => candidate.Name == member);
            Assert.AreEqual(method.IsProperty ? MemberKind.PropertyGet : MemberKind.Method, described.Kind);
            Assert.AreEqual(method.Parameters.Count, described.Parameters.Length);
        }
    }

    private static bool Has(ClassDescription declared, string member) => declared.Members.Any(candidate => candidate.Name == member);

    // The checked state is one shape in RDForms: a CheckBox's Value is a Variant, True, False or Null, as a ToggleButton's, not VB's Integer; and a
    // ListBox shows check boxes through CheckBoxes, a Boolean, in place of VB's Style and MSForms' ListStyle. VB's own class keeps its Integers.
    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("ToggleButton")]
    public void ACheckBoxsAndAToggleButtonsValue_IsAVariant_WithTripleState(string className)
    {
        var own = Own(className);

        Assert.AreEqual("Variant", own.Members.Single(candidate => candidate.Name == "Value" && candidate.Kind == MemberKind.PropertyGet).Type);
        var let = own.Members.Single(candidate => candidate.Name == "Value" && candidate.Kind == MemberKind.PropertyLet);
        Assert.AreEqual("Variant", let.Parameters.Single().Type);
        Assert.AreEqual("Boolean", own.Members.Single(candidate => candidate.Name == "TripleState" && candidate.Kind == MemberKind.PropertyGet).Type);
    }

    // A control named alone is its Value: If Check1 = True compares the same value as If Check1.Value = True. VB hides its default member under another name.
    [TestMethod]
    [DataRow("CheckBox", "Variant Variant")]
    [DataRow("OptionButton", "Boolean Boolean")]
    [DataRow("ToggleButton", "Variant Variant")]
    public void TheDefaultMember_OfAControlWithACheckedState_HasTheTypeOfItsValue(string className, string expected)
    {
        string TypesOf(Func<MemberDescription, bool> isIt) =>
            string.Join(" ", Own(className).Members.Where(isIt).Select(member => member.Type ?? member.Parameters.Single().Type));

        Assert.AreEqual(expected, TypesOf(member => member.Name == "Value"));
        Assert.AreEqual(expected, TypesOf(member => member.DispId == 0));
    }

    [TestMethod]
    public void AVBCheckBoxsValue_StaysAnInteger()
    {
        Assert.AreEqual("Integer", VB().Classes.Single(declared => declared.Name == "CheckBox").Members
            .Single(candidate => candidate.Name == "Value" && candidate.Kind == MemberKind.PropertyGet).Type);
    }

    // The text of a list's Value is VB's String: MSForms' Value of a list, the bound column, is a Variant and is not this member.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ComboBox")]
    [DataRow("ListBox")]
    public void AText_IsItsValue_AStringOnRDFormsClass_AndVBsKeepsItsText(string className)
    {
        var vb = VB().Classes.Single(declared => declared.Name == className);
        (MemberKind, string?)[] value = [.. Own(className).Members.Where(member => member.Name == "Value")
            .Select(member => (member.Kind, member.Kind == MemberKind.PropertyGet ? member.Type : member.Parameters.Single().Type))];

        CollectionAssert.AreEqual(new (MemberKind, string?)[] { (MemberKind.PropertyGet, "String"), (MemberKind.PropertyLet, "String") }, value);
        Assert.IsFalse(Has(Own(className), "Text"));
        Assert.IsTrue(Has(vb, "Text"));
        Assert.IsFalse(Has(vb, "Value"));
    }

    // VB's hidden default member says the member it stands for only where it is a String and RDForms' class names it Value: not on a CommandButton,
    // whose default member is a Boolean, nor on a Label, whose String is its Caption, nor on VB's own class.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ComboBox")]
    [DataRow("ListBox")]
    public void AHiddenStringDefaultMember_IsWrittenAsValue_AndNoOtherHere(string className)
    {
        static string?[] Written(ClassDescription declared) =>
            [.. declared.Members.Where(member => member.Name == "_Default").Select(member => member.WrittenAs?.WithoutArguments)];

        CollectionAssert.AreEqual(new[] { "Value", "Value" }, Written(Own(className)));
        Assert.IsFalse(Own(className).Members.Any(member => member.Name != "_Default" && member.WrittenAs is not null));
        CollectionAssert.AreEqual(new string?[] { null, null }, Written(Own("CommandButton")));
        CollectionAssert.AreEqual(new string?[] { null, null }, Written(Own("Label")));
        CollectionAssert.AreEqual(new string?[] { null, null }, Written(VB().Classes.Single(declared => declared.Name == className)));
    }

    [TestMethod]
    public void AListBoxs_CheckBoxes_ReplacesVBsStyleAndMSFormsListStyle()
    {
        var own = Own("ListBox");

        Assert.AreEqual("Boolean", own.Members.Single(candidate => candidate.Name == "CheckBoxes" && candidate.Kind == MemberKind.PropertyGet).Type);
        Assert.IsTrue(Has(own, "CheckBoxes"));
        Assert.IsFalse(Has(own, "Style"));
        Assert.IsFalse(Has(own, "ListStyle"));
        Assert.IsTrue(Has(VB().Classes.Single(declared => declared.Name == "ListBox"), "Style"));
    }

    // A form that is not ported keeps VB6's names: a port that converts values gives VB's class no member of RDForms' name either.
    [TestMethod]
    [DataRow("ListBox", "Style", "CheckBoxes")]
    [DataRow("ListBox", "MultiSelect", "SelectionMode")]
    [DataRow("ListBox", "IntegralHeight", null)]
    [DataRow("Image", "Stretch", "PictureSizeMode")]
    public void VBsClass_HasItsOwnMemberAsVB6DeclaresIt_AndNoneOfRDFormsName(string className, string member, string? rdformsName)
    {
        var vb = VB().Classes.Single(declared => declared.Name == className);
        var declared = Exported().Classes.Single(candidate => candidate.Name == className);
        MemberKind[] Kinds(ClassDescription of) => [.. of.Members.Where(candidate => candidate.Name == member).Select(candidate => candidate.Kind)];

        Assert.IsNotEmpty(Kinds(declared));
        CollectionAssert.AreEqual(Kinds(declared), Kinds(vb));
        if (rdformsName is not null)
            Assert.IsFalse(Has(vb, rdformsName));
    }

    [TestMethod]
    public void APropertyTheModelMakesWritableOnAnRDFormsForm_HasALetOrASet_OnRDFormsClass()
    {
        var writable = ComponentClasses.All.SelectMany(modelled => modelled.Properties
            .Where(property => property.ReadOnlyAtRunTime && !modelled.IsReadOnlyAtRunTime(property))
            .Select(property => (modelled.ClassName, property.Name))).ToList();

        Assert.IsNotEmpty(writable);
        var missing = writable.Where(expected => !Own(expected.ClassName).Members.Any(candidate =>
            candidate.Kind is MemberKind.PropertyLet or MemberKind.PropertySet
            && string.Equals(candidate.Name, expected.Name, StringComparison.OrdinalIgnoreCase)));
        Assert.AreEqual("", string.Join(", ", missing.Select(found => $"{found.ClassName}.{found.Name}")));
    }

    [TestMethod]
    public void AProjectsReferenceToFM20_FindsMSForms_TheExportAsWritten()
    {
        Assert.IsTrue(((ILibrarySource)RDFormsLibraries.Instance).TryGetByGuid(Guid.Parse("0D452EE1-E08F-101A-852E-02608C4D0BB4"), out var library));

        Assert.AreSame(MSForms(), library);
        Assert.AreEqual(("MSForms", "2.0", "FM20.DLL"), (library.Name, library.Origin!.Version, library.Origin.File));
        Assert.AreEqual(LibraryJson.Write(LibraryJson.Read(EmbeddedText("MSForms"))), LibraryJson.Write(library));
        Assert.HasCount(42, library.Enums);
    }

    [TestMethod]
    public void RDForms_HasAClassForEachOfTheModels_ThenForEachClassAPortMapPortsTo_AndNoTypeLibrary()
    {
        var library = RDForms();
        var names = library.Classes.Select(declared => declared.Name).ToArray();

        Assert.AreSame(library, RDForms());
        CollectionAssert.AreEqual(ComponentClasses.All.Select(modelled => modelled.ClassName).ToArray(), names.Take(ComponentClasses.All.Count).ToArray());
        CollectionAssert.AreEquivalent(new[] { "Control", "Controls", "Tab", "Tabs", "Pages", "DataObject", "ReturnEffect", "Font", "ListItems", "ListItem", "StatusBarItems", "StatusBarItem", "TreeItems", "TreeItem", "ListImages", "ListImage", "Screen", "Margin" },
            names.Skip(ComponentClasses.All.Count).ToArray());
        Assert.IsNull(library.Origin);
        Assert.IsTrue(library.Classes.All(declared => declared.DefaultInterface is null));
    }

    [TestMethod]
    public void RDForms_DependsOnVBAndMSForms_AndOnWhatTheyDependOn()
        => CollectionAssert.AreEqual(new[] { "VB", "DAO", "MSDATASRC", "StdFormat", "stdole", "VBRUN", "MSForms" },
            RDForms().DependsOn.Select(dependency => dependency.Name).ToArray());

    // fmPicPosition is FM20's other list of picture positions, which no member takes.
    [TestMethod]
    public void RDForms_DeclaresMSFormsEnumerations_AsFM20DeclaresThem_ButFmPicPosition()
    {
        var declaredByMSForms = RDForms().Enums.Where(declared => declared.Name.StartsWith("fm", StringComparison.Ordinal)).ToImmutableArray();
        var written = LibraryJson.Write(new LibraryDescription { Name = "L", Enums = declaredByMSForms });

        var expected = MSForms().Enums.Where(declared => declared.Name != "fmPicPosition").ToImmutableArray();
        Assert.AreEqual(LibraryJson.Write(new LibraryDescription { Name = "L", Enums = expected }), written);
        var scrollAction = RDForms().Enums.Single(declared => declared.Name == "fmScrollAction");
        Assert.AreEqual(0L, scrollAction.Members.Single(member => member.Name == "fmScrollActionNoChange").Value);
    }

    [TestMethod]
    [DataRow("Form")]
    [DataRow("TextBox")]
    [DataRow("Label")]
    [DataRow("Menu")]
    [DataRow("UserControl")]
    public void APortedClass_HasTheMembersAndEventsVBDescribes_First(string name)
    {
        var described = VB().Classes.Single(declared => declared.Name == name);
        var own = Own(name);
        // A member the port renames (VB's DrawWidth, RDForms' LineWidth) is declared where VB has it, under its RDForms name.
        var members = described.Members.Select(member => FormsPortMap.VB6.MemberOf(name, member.Name) is { IsRenamed: true } port ? port.RDFormsName : member.Name)
            .Distinct().ToArray();

        CollectionAssert.AreEqual(members, own.Members.Select(member => member.Name).Distinct().Take(members.Length).ToArray());
        // The events RDForms replaced are not among the first: Change by Changed, BeforeUpdate and AfterUpdate by Validated, and a Click the class has none of.
        var kept = described.Events.Where(raised => !(raised.Name is "BeforeUpdate" or "AfterUpdate")
            && !(raised.Name == "Change" && own.Events.Any(x => x.Name == "Changed"))
            && !(raised.Name == "Click" && !own.Events.Any(x => x.Name == "Click"))).Select(raised => raised.Name).ToArray();
        CollectionAssert.AreEqual(kept, own.Events.Take(kept.Length).Select(raised => raised.Name).ToArray());
        Assert.AreEqual((described.Description, described.IsCreatable), (own.Description, own.IsCreatable));
    }

    // Where VB's class and MSForms' have a member of one name, it is writable where either is: the Property Let only MSForms has, of VB's
    // type, with the dispatch identifier of VB's Property Get. VB's class keeps it read-only.
    [TestMethod]
    [DataRow("TextBox", "Name", "String")]
    [DataRow("Label", "Name", "String")]
    [DataRow("TextBox", "MultiLine", "Boolean")]
    [DataRow("TextBox", "HideSelection", "Boolean")]
    [DataRow("TextBox", "ScrollBars", "Integer")]
    [DataRow("Form", "ScrollBars", "Integer")]
    [DataRow("Frame", "ScrollBars", "Integer")]
    [DataRow("ListBox", "IntegralHeight", "Boolean")]
    [DataRow("ListBox", "SelectionMode", "Integer")]
    [DataRow("ComboBox", "DropDownStyle", "Integer")]
    public void AMemberWritableInEitherLibrary_IsWritable_OfVBsType(string className, string member, string type)
    {
        var accessors = Own(className).Members.Where(candidate => candidate.Name == member).ToList();

        var let = accessors.Single(candidate => candidate.Kind == MemberKind.PropertyLet);
        Assert.AreEqual(type, let.Parameters.Single().Type);
        Assert.AreEqual(accessors.Single(candidate => candidate.Kind == MemberKind.PropertyGet).DispId, let.DispId);
        Assert.IsFalse(VB().Classes.Single(declared => declared.Name == className).Members
            .Any(candidate => candidate.Name == member && candidate.Kind == MemberKind.PropertyLet));
    }

    // A control's Name Let renames only a control a program added; the description says so, as Microsoft Forms 2.0 refuses it (382) on a control of
    // the form's file.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("Label")]
    [DataRow("CommandButton")]
    public void AControlsNameLet_SaysItNamesOnlyAControlAProgramAdded(string className)
    {
        var let = Own(className).Members.Single(candidate => candidate.Name == "Name" && candidate.Kind == MemberKind.PropertyLet);

        StringAssert.Contains(let.Description, "Controls.Add");
        StringAssert.Contains(let.Description, "382");
    }

    // The wider parameter list wins: MSForms' List takes a row and a column, both optional, and is a Variant; its AddItem needs no item; its
    // Move takes five optional arguments. The dispatch identifiers are VB's.
    [TestMethod]
    [DataRow("ListBox", "List", MemberKind.PropertyGet, "0 2")]
    [DataRow("ListBox", "List", MemberKind.PropertyLet, "1 3")]
    [DataRow("ComboBox", "List", MemberKind.PropertyGet, "0 2")]
    [DataRow("ListBox", "AddItem", MemberKind.Method, "0 2")]
    [DataRow("ComboBox", "AddItem", MemberKind.Method, "0 2")]
    [DataRow("TextBox", "Move", MemberKind.Method, "0 5")]
    [DataRow("Image", "Move", MemberKind.Method, "0 5")]
    public void TheWiderParameterList_Wins_WithVBsDispatchIdentifier(string className, string member, MemberKind kind, string requiredAndTotal)
    {
        var own = Own(className).Members.Single(candidate => candidate.Name == member && candidate.Kind == kind);
        var vb = VB().Classes.Single(declared => declared.Name == className).Members.Single(candidate => candidate.Name == member && candidate.Kind == kind);

        var required = own.Parameters.Count(parameter => !parameter.IsOptional && !parameter.IsParamArray);
        Assert.AreEqual(requiredAndTotal, $"{required} {own.Parameters.Length}");
        Assert.AreEqual(vb.DispId, own.DispId);
        if (kind == MemberKind.PropertyGet)
            Assert.AreEqual("Variant", own.Type);
    }

    // A length in pixels is the Double the model holds; VB's and MSForms' is a Single, for a Visual Basic 6.0 form's code and a UserForm's.
    [TestMethod]
    [DataRow("Form", "Left Top Width Height")]
    [DataRow("TextBox", "Left Top Width Height")]
    [DataRow("PictureBox", "Left Top Width Height")]
    [DataRow("ToggleButton", "Left Top Width Height")]
    [DataRow("Control", "Left Top Width Height")]
    [DataRow("Frame", "ScrollLeft ScrollTop ScrollWidth ScrollHeight")]
    [DataRow("TabStrip", "TabFixedWidth TabFixedHeight")]
    public void ALengthInPixels_IsADouble_ReadAndAssigned(string className, string members)
    {
        foreach (var name in members.Split(' '))
        {
            var accessors = Own(className).Members.Where(member => member.Name == name).ToList();
            Assert.AreEqual("Double", accessors.Single(member => member.Kind == MemberKind.PropertyGet).Type, name);
            Assert.AreEqual("Double", accessors.Single(member => member.Kind == MemberKind.PropertyLet).Parameters[^1].Type, name);
        }
    }

    // a class with no counterpart in MSForms has VB's Move, whose first argument is typed.
    [TestMethod]
    [DataRow("PictureBox")]
    [DataRow("Shape")]
    public void MovesFirstArgument_IsADouble(string className)
        => Assert.AreEqual("Double", Own(className).Members.Single(member => member.Name == "Move").Parameters[0].Type);

    // the port writes a length in a scale as it is, and the model computes it in a Single's precision, as VB6 does.
    [TestMethod]
    [DataRow("Form", "ScaleWidth")]
    [DataRow("PictureBox", "CurrentX")]
    [DataRow("Line", "X1")]
    [DataRow("CommandButton", "FontSize")]
    public void ALengthInAScale_AndAFontsSize_AreTheSinglesVBDeclares(string className, string member)
        => Assert.AreEqual("Single", Own(className).Members.Single(candidate => candidate.Name == member && candidate.Kind == MemberKind.PropertyGet).Type);

    [TestMethod]
    public void AVisualBasic6FormsLengths_AreTheSinglesVBDeclares()
        => Assert.IsTrue(VB().Classes.Single(declared => declared.Name == "TextBox").Members
            .Where(member => member.Name == "Left").All(member => (member.Type ?? member.Parameters[^1].Type) == "Single"));

    // Where neither parameter list is wider, VB's stands: Selected and RemoveItem take an Integer index as VB's do.
    [TestMethod]
    [DataRow("ListBox", "Selected", "Integer")]
    [DataRow("ListBox", "RemoveItem", "Integer")]
    public void WhereNeitherParameterListIsWider_VBsStands(string className, string member, string type)
        => Assert.IsTrue(Own(className).Members.Where(candidate => candidate.Name == member).All(candidate => candidate.Parameters[0].Type == type));

    // A double click's handler takes Cancel, as MSForms' does; VB's class raises it with none, for a Visual Basic 6.0 form's handler.
    [TestMethod]
    [DataRow("Form")]
    [DataRow("TextBox")]
    [DataRow("ListBox")]
    [DataRow("Image")]
    public void DblClick_TakesCancel_AsMSFormsDoes(string className)
    {
        var cancel = Own(className).Events.Single(raised => raised.Name == "DblClick").Parameters.Single();

        Assert.AreEqual(("Cancel", "Boolean", false), (cancel.Name, cancel.Type, cancel.IsByVal));
        Assert.IsEmpty(VB().Classes.Single(declared => declared.Name == className).Events.Single(raised => raised.Name == "DblClick").Parameters);
    }

    // A CheckBox, an OptionButton and a ListBox raise Changed in RDForms, with none of MSForms' arguments, and no Change. VB6 gave them no
    // Change, and VB's library adds none: a VB6 form's Check1_Change is not a handler, as in VB6.
    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ListBox")]
    public void AValueControlVB6GaveNoChange_DeclaresChangedInRDForms_AndNoChangeInVB(string className)
    {
        Assert.IsFalse(VB().Classes.Single(declared => declared.Name == className).Events.Any(raised => raised.Name == "Change"));
        Assert.IsEmpty(Own(className).Events.Single(raised => raised.Name == "Changed").Parameters);
        Assert.IsFalse(Own(className).Events.Any(raised => raised.Name == "Change"));
    }

    // A class both legacy libraries port to: what a ported UserForm's code reaches on it under MSForms' port.
    [TestMethod]
    public void AClassBothLibrariesPortTo_HasFM20sMembers_UnderTheNamesThePortGivesThem()
    {
        Assert.IsTrue(Has(Own("TextBox"), "LineCount"));
        Assert.IsTrue(Has(Own("TextBox"), "ToolTipText"));
        Assert.IsFalse(Has(Own("TextBox"), "ControlTipText"));
        Assert.IsFalse(Has(Own("Form"), "InsideWidth"));
    }

    [TestMethod]
    public void AClassVBPortsTo_KeepsVBsDefaultMember_AndNoClassHasTwo()
    {
        static string[] Defaults(ClassDescription declared) => [.. declared.Members.Where(member => member.DispId == 0).Select(member => member.Name)];
        var vb = VB().Classes.ToDictionary(declared => declared.Name);
        foreach (var port in FormsPortMap.VB6.Types.Where(port => port.Kind == TypePortKind.Class && vb.ContainsKey(port.LegacyName)))
        {
            var own = Own(port.RDFormsName["RDForms.".Length..]);
            if (string.Equals(own.Name, port.LegacyName, StringComparison.OrdinalIgnoreCase))
                CollectionAssert.AreEqual(Defaults(vb[port.LegacyName]), Defaults(own), own.Name);
        }
        foreach (var declared in RDForms().Classes)
            Assert.IsLessThanOrEqualTo(1, Defaults(declared).Distinct(StringComparer.OrdinalIgnoreCase).Count(), declared.Name);
    }

    [TestMethod]
    public void AControlOfMSForms_HasFM20sMembers_AndItsExtenders_UnderThePortsNames()
    {
        var toggle = Own("ToggleButton");

        Assert.IsTrue(Has(toggle, "TripleState"));
        Assert.IsTrue(Has(toggle, "BoundValue"));
        Assert.IsTrue(Has(toggle, "OldLeft"));
        Assert.IsTrue(Has(toggle, "ToolTipText"));
        Assert.IsFalse(Has(toggle, "ControlTipText"));
        Assert.IsTrue(toggle.Events.Any(raised => raised.Name == "Validate"));
        Assert.IsFalse(toggle.Events.Any(raised => raised.Name == "Exit"));
    }

    [TestMethod]
    [DataRow("DataObject", "Clear GetFormat GetText SetText PutInClipboard GetFromClipboard StartDrag")]
    [DataRow("ReturnEffect", "Value")]
    [DataRow("Tab", "Name Tag Caption ToolTipText Enabled Visible Index")]
    [DataRow("Font", "Name Size Bold Italic Underline Strikethrough Weight Charset")]
    public void AHelperClassOfMSForms_HasFM20sMembers(string className, string members)
        => Assert.AreEqual(members, string.Join(" ", Own(className).Members.Select(member => member.Name).Distinct()));

    [TestMethod]
    [DataRow("Form", "ActiveControl", "Control")]
    [DataRow("TextBox", "Parent", "Object")]
    [DataRow("Image", "Parent", "Object")]
    [DataRow("Form", "Controls", "Object")]
    [DataRow("TextBox", "Value", "String")]
    [DataRow("TextBox", "BorderStyle", "Integer")]
    [DataRow("ListBox", "SelectedIndex", "Long")]
    [DataRow("ComboBox", "SelectedIndex", "Long")]
    [DataRow("ListBox", "ItemCount", "Long")]
    [DataRow("ComboBox", "ItemCount", "Long")]
    [DataRow("DriveListBox", "SelectedIndex", "Long")]
    [DataRow("DirListBox", "SelectedIndex", "Long")]
    [DataRow("FileListBox", "ItemCount", "Long")]
    [DataRow("CommandButton", "FontSize", "Single")]
    [DataRow("TextBox", "Font", "stdole.StdFont")]
    [DataRow("PictureBox", "Picture", "stdole.StdPicture")]
    [DataRow("Label", "Caption", "String")]
    [DataRow("ToggleButton", "Font", "Font")]
    [DataRow("MultiPage", "SelectedItem", "Page")]
    [DataRow("SpinButton", "Orientation", "fmOrientation")]
    [DataRow("ProgressBar", "Orientation", "fmOrientation")]
    [DataRow("ProgressBar", "Value", "Double")]
    [DataRow("ProgressBar", "Min", "Double")]
    [DataRow("ProgressBar", "Max", "Double")]
    [DataRow("ScrollBar", "Max", "Integer")]
    public void AMembersType_IsRDFormsOwn_OrQualifiedWithItsLibrary(string className, string member, string type)
        => Assert.AreEqual(type, Own(className).Members.First(candidate => candidate.Name == member).Type);

    // the controls of a container are of one class, so that code completes their members on each. A form's are As Object, as VB6 declares them.
    [TestMethod]
    public void EveryContainersControls_AreOfTheClassControls()
    {
        var containers = RDForms().Classes.Where(declared => Has(declared, "Controls") && declared.Name is not ("Form" or "MDIForm" or "UserControl" or "PropertyPage"))
            .ToDictionary(declared => declared.Name, declared => declared.Members.Single(member => member.Name == "Controls").Type);

        CollectionAssert.IsSubsetOf(new[] { "Frame", "Page", "StackPanel", "WrapPanel", "DockPanel", "GridPanel" }, containers.Keys);
        Assert.IsTrue(containers.Values.All(type => type == "Controls"), string.Join(", ", containers));
    }

    // One edge property: Appearance, with VB's Integer. A ToggleButton has no Appearance, and keeps MSForms' SpecialEffect.
    [TestMethod]
    public void SpecialEffect_IsNoMemberButAToggleButtons_AndAppearanceIsAnInteger()
    {
        CollectionAssert.AreEqual(new[] { "ToggleButton" },
            RDForms().Classes.Where(declared => Has(declared, "SpecialEffect")).Select(declared => declared.Name).ToArray());
        foreach (var className in new[] { "Form", "Frame", "Image", "TextBox" })
            Assert.AreEqual("Integer", Own(className).Members.Single(candidate => candidate.Name == "Appearance"
                && candidate.Kind == MemberKind.PropertyGet).Type, className);
    }

    // one concept, one type: every class that has such a member types it as the MSForms enum whose values the model's has.
    [TestMethod]
    [DataRow("PictureSizeMode", "fmPictureSizeMode")]
    [DataRow("PicturePosition", "fmPicturePosition")]
    public void EveryClassesMemberOfAnFmConcept_HasTheOneType(string member, string type)
    {
        var typed = RDForms().Classes.SelectMany(declared => declared.Members.Where(candidate => candidate.Name == member
            && candidate.Kind == MemberKind.PropertyGet).Select(candidate => (declared.Name, candidate.Type))).ToList();

        Assert.IsNotEmpty(typed);
        Assert.IsEmpty(typed.Where(found => found.Type != type), string.Join(", ", typed.Where(found => found.Type != type)));
    }

    // the model's enum holds every value of the fm enum it is typed as, so that assigning a constant of the library's never raises error 380.
    [TestMethod]
    [DataRow(typeof(PictureSizeMode), "fmPictureSizeMode")]
    [DataRow(typeof(PicturePosition), "fmPicturePosition")]
    public void AModelEnum_HoldsEveryValueOfItsFmEnum(Type model, string fmEnum)
    {
        var declared = RDForms().Enums.Single(candidate => candidate.Name == fmEnum).Members.Select(member => Convert.ToInt64(member.Value)).Order();
        var held = Enum.GetValues(model).Cast<object>().Select(Convert.ToInt64).Order();

        CollectionAssert.AreEqual(declared.ToArray(), held.ToArray());
    }

    [TestMethod]
    public void NothingInRDForms_IsAnAddition()
        => Assert.IsFalse(RDForms().Classes.Any(declared => declared.IsAddition
            || declared.Members.Any(member => member.IsAddition) || declared.Events.Any(raised => raised.IsAddition)));

    // The step test of the classes no class of VB ports to: what a running program reaches on the model's class is in the description.
    [TestMethod]
    public void AClassVBPortsNoClassTo_HasWhatAProgramReachesOnTheModelsClass()
    {
        var ported = FormsPortMap.VB6.Types.Where(port => port is { Kind: TypePortKind.Class, LegacyLibrary: "VB" }).Select(port => port.RDFormsName).ToHashSet();
        var unported = ComponentClasses.All.Where(modelled => !ported.Contains(modelled.TypeName)).ToList();
        Assert.IsNotEmpty(unported);
        foreach (var modelled in unported)
        {
            var own = Own(modelled.ClassName);
            var reached = modelled.Properties.Where(property => !modelled.IsNotAvailableAtRunTime(property)).Select(property => property.Name)
                .Concat(modelled.Methods.Select(method => method.Name));
            // A control of a former form has an Align, which is Dock here.
            foreach (var member in reached.Where(member => member != "Align"))
                Assert.IsTrue(own.Members.Any(candidate => string.Equals(candidate.Name, member, StringComparison.OrdinalIgnoreCase)), $"{modelled.ClassName}.{member}");
            foreach (var raised in modelled.Events)
                Assert.IsTrue(own.Events.Any(candidate => string.Equals(candidate.Name, raised.Name, StringComparison.OrdinalIgnoreCase)), $"{modelled.ClassName}.{raised.Name}");
        }
    }

    [TestMethod]
    public void AToggleButtonsValue_IsItsDefault_AndAProgramReadsAndWritesIt()
    {
        var value = Own("ToggleButton").Members.Where(member => member.Name == "Value").ToList();

        CollectionAssert.AreEqual(new[] { MemberKind.PropertyGet, MemberKind.PropertyLet }, value.Select(member => member.Kind).ToArray());
        Assert.IsTrue(value.All(member => member.DispId == 0));
        Assert.AreEqual(1, Own("ToggleButton").Members.Where(member => member.DispId == 0).Select(member => member.Name).Distinct().Count());
    }

    [TestMethod]
    public void RDForms_WritesAndReadsBackTheSame()
    {
        var written = LibraryJson.Write(RDForms());

        Assert.AreEqual(written, LibraryJson.Write(LibraryJson.Read(written)));
        Assert.IsFalse(written.Contains("\"isAddition\"", StringComparison.Ordinal));
    }

    // RD-VBA code names Clipboard and Screen with nothing before them: each is a read-only property of a module, as VB's are of its
    // Global, whose key RDCore answers.
    [TestMethod]
    [DataRow("Clipboard", "DataObject")]
    [DataRow("Screen", "Screen")]
    public void AGlobalObject_IsAReadOnlyPropertyOfAModule(string name, string type)
    {
        var declared = new LibrarySymbolReader(new Uri("file:///c:/ws/"), true).Read([RDForms(), VB()]).OfType<VBPropertyGetMemberSymbol>()
            .Single(member => member.GetProperty(SymbolProperties.ExternalTarget) == $"RDForms.Globals.{name}/get");

        Assert.AreEqual(name, declared.Name);
        Assert.IsNotInstanceOfType<RDCore.SDK.Model.Types.VBUnresolvedType>(declared.ResolvedType);
        Assert.AreEqual(type.Split('.')[^1], declared.ResolvedType.Name);
        Assert.IsEmpty(declared.Parameters);
        Assert.AreEqual(type, RDForms().Modules.Single(module => module.Name == "Globals").Members.Single(member => member.Name == name).Type);
    }

    // the platform answers each function by its key; RDForms declares it and computes nothing.
    [TestMethod]
    public void TheUnitsModule_HasTheSixConversions_EachADoubleInAndOut()
    {
        var declared = new LibrarySymbolReader(new Uri("file:///c:/ws/"), true).Read([RDForms(), VB()]).OfType<VBFunctionMemberSymbol>()
            .Where(member => member.GetProperty(SymbolProperties.ExternalTarget) is { } key && key.StartsWith("RDForms.Units.", StringComparison.Ordinal))
            .ToArray();

        Expect.Lines(
            [
                "RDForms.Units.TwipsToPixels/method Twips Double Double",
                "RDForms.Units.PixelsToTwips/method Pixels Double Double",
                "RDForms.Units.PointsToPixels/method Points Double Double",
                "RDForms.Units.PixelsToPoints/method Pixels Double Double",
                "RDForms.Units.InchesToPixels/method Inches Double Double",
                "RDForms.Units.PixelsToInches/method Pixels Double Double",
            ],
            declared.Select(member => $"{member.GetProperty(SymbolProperties.ExternalTarget)} "
                + $"{member.Parameters.Single().Name} {member.Parameters.Single().ResolvedType.Name} {member.ResolvedType.Name}"));
    }

    // VB's Screen measures in twips. RDForms' declares the members it answers, its size a Double in pixels.
    [TestMethod]
    public void TheScreen_IsRDFormsOwn_WithItsSizeInPixels()
    {
        var screen = Own("Screen");

        Expect.Lines(["PropertyGet Height Double", "PropertyGet MousePointer Integer", "PropertyLet MousePointer ", "PropertyGet TwipsPerPixelX Single",
            "PropertyGet TwipsPerPixelY Single", "PropertyGet Width Double"], screen.Members.Select(member => $"{member.Kind} {member.Name} {member.Type}"));
        Assert.IsTrue(screen.Members.Where(member => member.Name is "Height" or "Width").All(member => member.Description!.Contains("in pixels")));
        Assert.AreEqual("Single", VB().Classes.Single(declared => declared.Name == "Screen").Members.Single(member => member.Name == "Width").Type);
    }

    [TestMethod]
    public void APortedFormsSymbol_HasItsCaptionAndShow()
    {
        var symbols = new LibrarySymbolReader(new Uri("file:///c:/ws/"), true).Read([RDForms()]).ToArray();
        var form = symbols.OfType<VBClassModuleSymbol>().Single(declared => declared.Name == "Form");

        Assert.IsTrue(form.Members.Any(member => member.Name == "Caption"));
        Assert.IsTrue(form.Members.Any(member => member.Name == "Show"));
    }

    // One font object serves as VB's Font, a stdole.StdFont, and as MSForms', an RDForms.Font: an RDForms.Font is a stdole.StdFont as well, with stdole
    // listed after RDForms.
    [TestMethod]
    public void AFont_IsAStdFont_AsWell()
    {
        var stdole = new LibraryDescription { Name = "stdole", Classes = [new ClassDescription { Name = "StdFont" }] };

        var symbols = new LibrarySymbolReader(new Uri("file:///c:/ws/"), true).Read([RDForms(), stdole]).OfType<VBClassModuleSymbol>().ToArray();
        var font = symbols.Single(declared => declared.Name == "Font");
        var stdFont = symbols.Single(declared => declared.Name == "StdFont");

        CollectionAssert.AreEqual(new[] { "stdole.StdFont" }, RDForms().Classes.Single(declared => declared.Name == "Font").Implements.ToArray());
        Assert.IsTrue(font.ImplementedInterfaces.Any(implemented => implemented.Uri.AbsoluteUri == stdFont.Uri.AbsoluteUri));
        Assert.IsFalse(symbols.Where(declared => declared.Name != "Font").Any(declared => declared.ImplementedInterfaces.Any(implemented => implemented.Name == "StdFont")),
            "only the font is a stdole.StdFont");
    }

    [TestMethod]
    public void AListBoxsColumns_IsVBsNumber_AndNoMemberOfRDForms()
    {
        Assert.IsTrue(Has(VB().Classes.Single(declared => declared.Name == "ListBox"), "Columns"));
        Assert.IsFalse(Has(Own("ListBox"), "Columns"));
    }

    // The rows are assigned with a Let, and Nothing with a Set; a form's file alone has the columns.
    // Without its type, ShowOpen would be a Sub, and "If dialog.ShowOpen Then" would not compile.
    [TestMethod]
    [DataRow("ShowOpen", "Boolean")]
    [DataRow("ShowSave", "Boolean")]
    [DataRow("ShowPrinter", null)]
    public void ACommonDialogsMethod_ReturnsWhetherAFileWasChosen_ButShowPrinter(string name, string? type)
    {
        var method = Own("CommonDialog").Members.Single(candidate => candidate.Name == name);

        Assert.AreEqual(MemberKind.Method, method.Kind);
        Assert.AreEqual(type, method.Type);
        Assert.IsTrue(method.Parameters.IsEmpty);
    }

    [TestMethod]
    public void ADataGridsItemsSource_IsAVariantReadLetAndSet_AndItsColumnsAreNoMember()
    {
        var members = Own("DataGrid").Members;
        var accessors = members.Where(member => member.Name == "ItemsSource").ToList();

        CollectionAssert.AreEqual(new[] { MemberKind.PropertyGet, MemberKind.PropertyLet, MemberKind.PropertySet }, accessors.Select(member => member.Kind).ToArray());
        Assert.AreEqual("Variant Variant Variant", string.Join(" ", accessors.Select(member => member.Type ?? member.Parameters.Single().Type)));
        Assert.IsFalse(members.Any(member => member.Name == "Columns"));
    }

    // Every type a member or an event of RDForms names: an intrinsic type, a type of RDForms, a type of VB or of MSForms qualified with its
    // library, or a type of another library they depend on, qualified with it.
    [TestMethod]
    public void EveryTypeRDFormsNames_IsDescribed()
    {
        var library = RDForms();
        var own = library.Classes.Select(declared => declared.Name).Concat(library.Enums.Select(declared => declared.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var vb = VB().Classes.Select(declared => declared.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var msforms = MSForms().Classes.Select(declared => declared.Name).Concat(MSForms().Enums.Select(declared => declared.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var libraries = library.DependsOn.Select(dependency => dependency.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Of(string library, string name) => string.Equals(library, name, StringComparison.OrdinalIgnoreCase);
        bool Described(string type) => Intrinsic.Contains(type, StringComparer.OrdinalIgnoreCase) || own.Contains(type)
            || type.Split('.') is [var qualifier, var name]
                && (Of(qualifier, RDFormsLibraries.RDForms) ? own.Contains(name)
                    : Of(qualifier, RDFormsLibraries.VB) ? vb.Contains(name)
                    : Of(qualifier, RDFormsLibraries.MSForms) ? msforms.Contains(name)
                    : libraries.Contains(qualifier));

        var types = library.Classes
            .SelectMany(declared => declared.Members.SelectMany(member => member.Parameters.Select(parameter => parameter.Type).Append(member.Type))
                .Concat(declared.Events.SelectMany(raised => raised.Parameters.Select(parameter => parameter.Type))))
            .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);
        Assert.AreEqual(string.Empty, string.Join(" ", types.Where(type => !Described(type)).Order()));
    }
}
