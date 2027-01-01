using System.Collections.Immutable;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using RDCore.Forms.Model;
using RDCore.SDK.Workspace.Forms;
using RDCore.SDK.Workspace.Pictures;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Xaml;

// Reads a loaded document into the model, reporting what it keeps as text. `named` is called with the Name attribute of each component
// the model holds, in the document's order, and with the component; `referred` with each ContextMenu, DefaultButtonName and CancelButtonName
// attribute a component sets, which names a component of the form; `read` with the element of each
// component, a panel without a name included, as `named`; `written` with each attribute or property element that writes a property of the model as text, its font or its
// list items, and the component, also where its value is refused. `pictures` gives the picture of a file that the document names; without it,
// only the path is read.
internal sealed class FormXamlReader(
    FormXamlDiagnosticBag diagnostics, Action<XAttribute, ComponentInstance>? named = null, Action<XAttribute>? referred = null,
    Action<ComponentInstance, PropertyDefinition, XObject>? written = null, Action<XElement, ComponentInstance>? read = null,
    FormPictureOpener? pictures = null)
{
    // The attributes of the format 2026.1 that this version cannot show.
    private static readonly HashSet<string> ReservedAttributes = new(StringComparer.OrdinalIgnoreCase) { "ViewModel", "BindingContext" };

    // The most of a reserved value that the message shows.
    private const int ShownCharacters = 40;

    private XNamespace ns = FormXaml.Namespace;
    private FormFormat format;
    private FormDefinition? form;

    // Where the root names its default and cancel buttons, checked once every button is read.
    private readonly List<(PropertyDefinition<string> Property, XObject At)> buttonNames = [];

    // What each path of the document gave: a file is asked for once, however many controls show it.
    private readonly Dictionary<string, (byte[]? Picture, string? Problem)> opened = new(StringComparer.Ordinal);

    // A former document's FormatVersion, or 0 where it has none that can be read.
    public int Version { get; private set; }

    // Why a document of a later version of RDForms is not read; null where it is not one.
    public FormDesignerFormatException? Refusal { get; private set; }

    // Names RDForms gave properties before, which a file saved by an older version holds: the class and the name written, the property
    // now, and the new name of each value that was renamed. RDForms' own old names, so not the port map's.
    private sealed record FormerName(ComponentClass Class, string Name, PropertyDefinition Property, IReadOnlyDictionary<string, string>? Values = null)
    {
        // Whether the class has another property of the former name now. The older versions wrote a number there, where this one writes a name.
        public bool IsTaken => Class.Property(Name) is not null;
    }

    // MultiSelect's members by the names a file holds, read as an enumeration's are: without regard to case. A number stays as it is.
    // Declared before FormerNames, which holds it.
    private static readonly Dictionary<string, string> FormerSelectionModes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["None"] = "Single",
        ["Simple"] = "Multiple",
    };

    private static readonly FormerName[] FormerNames =
    [
        new(ComponentClasses.TextBox, "Text", P.TextValue),
        new(ComponentClasses.ComboBox, "Text", P.TextValue),
        new(ComponentClasses.ComboBox, "Style", P.DropDownStyle),
        new(ComponentClasses.CommandButton, "Style", P.ButtonStyle),
        new(ComponentClasses.CheckBox, "Style", P.ButtonStyle),
        new(ComponentClasses.OptionButton, "Style", P.ButtonStyle),
        new(ComponentClasses.CheckBox, "Alignment", P.CheckAlign),
        new(ComponentClasses.OptionButton, "Alignment", P.CheckAlign),
        new(ComponentClasses.MultiPage, "Style", P.TabStyle),
        new(ComponentClasses.MultiPage, "Value", P.SelectedIndex),
        new(ComponentClasses.TabStrip, "Style", P.TabStyle),
        new(ComponentClasses.TabStrip, "Value", P.SelectedIndex),
        new(ComponentClasses.Shape, "BorderStyle", P.LineStyle),
        new(ComponentClasses.Shape, "BorderWidth", P.LineWidth),
        new(ComponentClasses.Line, "BorderStyle", P.LineStyle),
        new(ComponentClasses.Line, "BorderWidth", P.LineWidth),
        new(ComponentClasses.Form, "DrawWidth", P.LineWidth),
        new(ComponentClasses.PictureBox, "DrawWidth", P.LineWidth),
        new(ComponentClasses.UserControl, "DrawWidth", P.LineWidth),
        new(ComponentClasses.ListBox, "MultiSelect", P.SelectionMode, FormerSelectionModes),
        new(ComponentClasses.FileListBox, "MultiSelect", P.SelectionMode, FormerSelectionModes),
    ];

    // The elements an older version wrote for a scroll bar, one class for each orientation: both are a ScrollBar.
    private static readonly Dictionary<string, ControlOrientation> FormerScrollBars = new()
    {
        ["HScrollBar"] = ControlOrientation.Horizontal,
        ["VScrollBar"] = ControlOrientation.Vertical,
    };

    public FormDefinition? Read(XElement root)
    {
        var known = FormXaml.FormatOf(root.Name.NamespaceName, out var later);
        if (later is not null)
        {
            Refuse(K.LaterFormat, LineOf(root), later);
            return null;
        }

        var rootClass = known is null ? null : ClassOf(root.Name.LocalName);
        if (rootClass is not { Kind: ComponentKind.Root })
        {
            diagnostics.Add(K.NotAForm, LineOf(root), root.Name.ToString());
            return null;
        }

        ns = root.Name.Namespace;
        format = known!.Value;
        var name = NameOf(root);
        if (string.IsNullOrWhiteSpace(name))
        {
            diagnostics.Add(K.NamelessComponent, FormXamlSeverity.Error, LineOf(root), rootClass.ClassName);
            return null;
        }

        var instance = new ComponentInstance(rootClass, name) { Format = format };
        named?.Invoke(root.Attribute("Name")!, instance);
        read?.Invoke(root, instance);
        form = new FormDefinition(instance);
        if (format == FormFormat.Former)
            ReadVersion(root, instance);
        ReadComponent(root, instance, depth: 1);
        if (Refusal is not null)
            return null;
        CheckButtonNames(instance);
        if (Version == 1)
            StateTwips(form);
        return form;
    }

    // Something reserved for a later version: the document is not read further, so the message is about the first one.
    private void Reserve(string what, XObject at) =>
        Refuse(K.ReservedForLaterVersion, LineOf(at), FormDesignerFormatException.ReservedForLaterVersion(what),
            FormDesignerFormatException.ReservedForLaterVersion(what, LineOf(at)));

    // The diagnostic has its line beside its message, and the refusal the platform is told has it in the message.
    private void Refuse(K kind, int line, FormDesignerFormatException refusal, FormDesignerFormatException? withLine = null)
    {
        if (Refusal is not null)
            return;
        Refusal = withLine ?? refusal;
        diagnostics.Refuse(kind, line, refusal);
    }

    // The text of a value of a component or an item: in 2026.1, a { at its start is reserved, and {} before it says that it is only text.
    private string TextOf(string text, XObject at)
    {
        if (format != FormFormat.V2026_1)
            return text;
        if (FormXamlValues.IsReserved(text))
            Reserve(text.Length > ShownCharacters ? text[..ShownCharacters] + "…" : text, at);
        return FormXamlValues.Unescaped(text);
    }

    // Whether an attribute, or a property written as an element, is reserved; it then refuses the document.
    private bool IsReserved(string name, XObject at)
    {
        if (format != FormFormat.V2026_1 || !ReservedAttributes.Contains(name))
            return false;
        Reserve(name, at);
        return true;
    }

    // An item's element, or a Font, before its members are read: its attributes then have the text they mean.
    private XElement Item(XElement item)
    {
        foreach (var attribute in item.Attributes())
        {
            if (attribute.IsNamespaceDeclaration || attribute.Name.Namespace != XNamespace.None || IsReserved(attribute.Name.LocalName, attribute))
                continue;
            var text = TextOf(attribute.Value, attribute);
            if (text.Length != attribute.Value.Length)
                attribute.Value = text;
        }

        return item;
    }

    // The name an element gives its component. What is reserved in it is reported with the element's other attributes.
    private string? NameOf(XElement element)
    {
        var name = (string?)element.Attribute("Name");
        return name is not null && format == FormFormat.V2026_1 ? FormXamlValues.Unescaped(name) : name;
    }

    // Version 1 left out a ScaleMode of twips, its default. The components state it, so that the form's code measures and draws as it did.
    private static void StateTwips(FormDefinition form)
    {
        foreach (var component in form.Components.Where(c => c.Class.Has(P.ScaleMode) && !c.IsSet(P.ScaleMode)))
            component.Set(P.ScaleMode, ScaleMode.Twip);
        form.LinesFromTwips();
    }

    private void ReadVersion(XElement root, ComponentInstance instance)
    {
        var attribute = root.Attribute("FormatVersion");
        if (attribute is null || !int.TryParse(attribute.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var version) || version < 1)
        {
            diagnostics.Add(K.InvalidValue, LineOf((XObject?)attribute ?? root), instance.Name, "FormatVersion", attribute?.Value ?? "");
            return;
        }

        Version = version;
        if (version > FormXaml.FormatVersion)
            diagnostics.Add(K.NewerFormatVersion, LineOf(attribute), version, FormXaml.FormatVersion);
    }

    // Depth first, in the document's order, on an explicit stack: a deep nesting costs no call stack.
    private void ReadComponent(XElement element, ComponentInstance instance, int depth)
    {
        var pending = new Stack<(IEnumerator<XElement> Children, XElement Element, ComponentInstance Instance, int Depth)>();
        Open(element, instance, depth);
        while (Refusal is null && pending.TryPeek(out var top))
        {
            if (!top.Children.MoveNext())
            {
                top.Children.Dispose();
                pending.Pop();
                continue;
            }

            if (ReadChild(top.Children.Current, top.Element, top.Instance, top.Depth) is { } component)
                Open(top.Children.Current, component, top.Depth + 1);
        }

        void Open(XElement element, ComponentInstance instance, int depth)
        {
            foreach (var attribute in element.Attributes())
                ReadAttribute(attribute, instance);
            if (instance.IsUnnamed && IsOwnArea(element, instance))
                instance.Container!.TakeAsOwnArea(instance);
            pending.Push((element.Elements().GetEnumerator(), element, instance, depth));
        }
    }

    // Whether a GridPanel without a name is the own area of what holds it: the first one directly in a form, a Frame, a PictureBox or a page that is held to
    // all four sides, and writes nothing else than rows, columns and padding.
    private static bool IsOwnArea(XElement element, ComponentInstance panel) =>
        ReferenceEquals(panel.Class, ComponentClasses.GridPanel) && panel.Holder is { IsUnnamed: false, OwnArea: null } holder
        && (ReferenceEquals(holder.Class, ComponentClasses.Form) || ReferenceEquals(holder.Class, ComponentClasses.UserControl)
            || ReferenceEquals(holder.Class, ComponentClasses.PropertyPage) || ReferenceEquals(holder.Class, ComponentClasses.Frame)
            || ReferenceEquals(holder.Class, ComponentClasses.PictureBox) || ReferenceEquals(holder.Class, ComponentClasses.Page))
        && panel.Get(P.Anchor) == (AnchorSides.Left | AnchorSides.Top | AnchorSides.Right | AnchorSides.Bottom)
        && panel.Index is null && panel.UnmodelledProperties.Count == 0
        && panel.SetValues.Keys.All(property => property == P.Anchor || property == P.RowHeights || property == P.ColumnWidths || property == P.Padding)
        && element.Elements().All(child => !child.Name.LocalName.StartsWith("GridPanel.", StringComparison.Ordinal));

    // What holds the children of an element: an own area's are its holder's.
    private static ComponentInstance HolderFor(ComponentInstance instance) => instance.IsOwnArea ? instance.Container! : instance;

    // What a message calls a component.
    private static string NameFor(ComponentInstance instance) => instance.IsUnnamed ? instance.Class.ClassName : instance.Name;

    private void ReadAttribute(XAttribute attribute, ComponentInstance instance)
    {
        // Namespace declarations, and the attributes of other namespaces, such as xml:space, are the XML's own.
        if (attribute.IsNamespaceDeclaration || attribute.Name.Namespace != XNamespace.None)
            return;
        var name = attribute.Name.LocalName;
        if (IsReserved(name, attribute))
            return;
        var text = TextOf(attribute.Value, attribute);
        if (name == "Name" || name == "FormatVersion" && format == FormFormat.Former && instance.Class.Kind == ComponentKind.Root)
            return;
        if (name == "Index")
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index <= 32767)
                instance.Index = index;
            else
                Invalid(instance, name, text, attribute);
            return;
        }

        ReadValue(instance, name, text, attribute);
    }

    // A property's value written as text, in an attribute or a property element.
    private void ReadValue(ComponentInstance instance, string name, string text, XObject at)
    {
        // How the form lists its controls: not a property, so that no code and no designer has it.
        if (format == FormFormat.V2026_1 && instance.Class.Kind == ComponentKind.Root && name.Equals(FormXaml.ControlsOrder, StringComparison.OrdinalIgnoreCase))
        {
            if (text.Equals(FormXaml.FrontToBack, StringComparison.OrdinalIgnoreCase))
                form!.ListsFrontToBack = true;
            else
                Invalid(instance, FormXaml.ControlsOrder, text, at);
            return;
        }

        if (format == FormFormat.V2026_1 && FormDefinition.IsStacked(instance) && !instance.IsUnnamed
            && name.Equals(FormXaml.ControlsIndex, StringComparison.OrdinalIgnoreCase))
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var listed))
                instance.ControlsIndex = listed;
            else
                Invalid(instance, FormXaml.ControlsIndex, text, at);
            return;
        }

        // A property only a running program sets is not the form's.
        var property = instance.Class.Property(name) is { } modelled && FormLayout.Has(format, modelled) ? modelled : null;
        var value = text;
        // What is kept as text keeps the name the file wrote for a former one.
        var kept = property?.Name ?? name;
        if (format == FormFormat.Former && Array.Find(FormerNames, f => f.Class == instance.Class && f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } former
            && (!former.IsTaken || int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
        {
            written?.Invoke(instance, former.Property, at);
            // Where the file has the new name too, it wins: read later, it overwrites this one; read earlier, it is set already.
            if (instance.IsSet(former.Property))
                return;
            property = former.Property;
            value = former.Values?.GetValueOrDefault(text.Trim()) ?? text;
        }
        else if (property is { RunTimeOnly: false })
            written?.Invoke(instance, property, at);

        if (property is null or { RunTimeOnly: true })
        {
            diagnostics.Add(K.UnknownProperty, LineOf(at), NameFor(instance), name);
            instance.UnmodelledProperties.Add(new UnmodelledProperty(name, text));
        }
        else if (property.ValueType == typeof(byte[]) && FormXamlValues.IsPicturePath(value, format))
            instance.ReadPicture(property, value, OpenPicture(value, instance, property.Name, at, property));
        else if (!FormXamlValues.TryParse(property.ValueType, value, out var parsed) || !instance.TryRead(property, parsed))
            Invalid(instance, kept, text, at);
        else if (property == P.ContextMenu && at is XAttribute reference)
            referred?.Invoke(reference);
        else if (property == P.DefaultButtonName || property == P.CancelButtonName)
        {
            buttonNames.Add(((PropertyDefinition<string>)property, at));
            if (at is XAttribute button)
                referred?.Invoke(button);
        }
    }

    // The picture of a file that the document names, or null where there is none to show, which is reported where the reader was given the files. `place` is
    // what names it in the component: a property, or a member of an item.
    private byte[]? OpenPicture(string path, ComponentInstance instance, string place, XObject at, PropertyDefinition? property = null)
    {
        if (pictures is null)
            return null;
        if (!opened.TryGetValue(path, out var file))
        {
            var bytes = pictures(path, out var problem);
            opened[path] = file = (bytes, problem);
        }

        var (picture, why) = file;
        if (picture is not null)
        {
            if (FormPictures.Inspect(picture, out _) is not null)
                why = FormXamlDiagnosticBag.Text("PictureRefused", path, PictureHeader.MaxBytes / (1024 * 1024));
            else if (property?.Accepts(picture) == false)
                why = FormXamlDiagnosticBag.Text("IconRefused", path);
            else
                return picture;
        }

        if (why is not null)
            diagnostics.Add(K.PictureNotRead, LineOf(at), NameFor(instance), place, why);
        return null;
    }

    // A name no button of the form has is reported and kept as text, as any value a property cannot take.
    private void CheckButtonNames(ComponentInstance root)
    {
        foreach (var (property, at) in buttonNames)
        {
            var name = root.Stored(property);
            if (name.Length == 0 || DialogButtons.Named(root, name) is not null)
                continue;
            root.Reset(property);
            Invalid(root, property.Name, name, at);
        }
    }

    private void Invalid(ComponentInstance instance, string property, string text, XObject at)
    {
        diagnostics.Add(K.InvalidValue, LineOf(at), NameFor(instance), property, text);
        instance.UnmodelledProperties.Add(new UnmodelledProperty(property, text));
    }

    // Reads a child element of a component, and returns the component it is, placed, whose own attributes and children are then read.
    private ComponentInstance? ReadChild(XElement child, XElement element, ComponentInstance instance, int depth)
    {
        var local = child.Name.LocalName;
        if (child.Name.Namespace != ns)
        {
            Unmodelled(child, instance);
            return null;
        }

        var dot = local.IndexOf('.');
        if (dot >= 0)
        {
            if (local[..dot] == element.Name.LocalName)
                ReadPropertyElement(child, local[(dot + 1)..], instance);
            else
                Unmodelled(child, instance);
            return null;
        }

        if (local == "UnmodelledComponent")
        {
            var holder = HolderFor(instance);
            holder.UnmodelledContents.Add(new UnmodelledComponent((string?)child.Attribute("TypeName") ?? "", (string?)child.Attribute("Name") ?? "",
                holder.Arranged.Count, child.Value));
            return null;
        }

        var orientation = ControlOrientation.Auto;
        var isFormerScrollBar = format == FormFormat.Former && FormerScrollBars.TryGetValue(local, out orientation);
        var componentClass = isFormerScrollBar ? ComponentClasses.ScrollBar : ClassOf(local);
        var isPanel = componentClass is not null && ComponentClasses.IsPanel(componentClass);
        if (componentClass is null || componentClass.Kind == ComponentKind.Root || isPanel && format != FormFormat.V2026_1)
        {
            Unmodelled(child, instance);
            return null;
        }

        var name = NameOf(child);
        var isUnnamed = string.IsNullOrWhiteSpace(name);
        // A panel only arranges what it holds, and can do without a name.
        if (isUnnamed && !isPanel)
        {
            diagnostics.Add(K.NamelessComponent, LineOf(child), componentClass.ClassName);
            Keep(child, componentClass.TypeName, "", instance);
            return null;
        }

        if (depth >= FormXaml.MaxNestingDepth)
        {
            diagnostics.Add(K.NestingTooDeep, LineOf(child), isUnnamed ? componentClass.ClassName : name!, FormXaml.MaxNestingDepth);
            Keep(child, componentClass.TypeName, name ?? "", instance);
            return null;
        }

        var component = isUnnamed ? ComponentInstance.Unnamed(componentClass) : new ComponentInstance(componentClass, name!);
        if (isFormerScrollBar)
            component.Set(P.Orientation, orientation);
        // The component or the panel without a name that directly holds it.
        var given = HolderFor(instance);
        var container = given;
        while (container is not null && !CanHold(container, component))
            container = container.Holder;
        if (container is null)
        {
            diagnostics.Add(K.UnplaceableComponent, LineOf(child), NameFor(component));
            Keep(child, componentClass.TypeName, name ?? "", instance);
            return null;
        }

        // A menu item written in a form's own area, or in another panel without a name, is the form's all the same.
        if (!ReferenceEquals(container, given))
            diagnostics.Add(K.MisplacedComponent, LineOf(child), NameFor(component), NameFor(given), NameFor(container));
        if (!isUnnamed)
            component.SetContainer(container.IsUnnamed ? container.Container : container);
        if (isUnnamed || container.IsUnnamed)
            component.ArrangeIn(container);
        if (!isUnnamed)
            named?.Invoke(child.Attribute("Name")!, component);
        read?.Invoke(child, component);
        return component;
    }

    // As ComponentInstance.SetContainer places: a menu item in a root or another menu item, a control in a container that holds its class.
    // A root holds both but a page, so the walk out of a component ends at the root, or past it for a page outside a MultiPage.
    private static bool CanHold(ComponentInstance container, ComponentInstance component) =>
        component.Class.Kind == ComponentKind.Menu
            ? container.Class.Kind is ComponentKind.Root or ComponentKind.Menu
            : ComponentClasses.CanHold(container.Class, component.Class);

    private void ReadPropertyElement(XElement element, string name, ComponentInstance instance)
    {
        if (IsReserved(name, element))
            return;
        switch (name)
        {
            case "Font" when instance.Class.Has(P.Font):
                written?.Invoke(instance, P.Font, element);
                ReadFont(element, instance);
                return;
            case "Items" when instance.Class.Has(P.Items):
                ReadItems(element, instance, former: false);
                return;
            case "List" when format == FormFormat.Former && instance.Class.Has(P.Items):
                ReadItems(element, instance, former: true);
                return;
            case "Items" when instance.Class.Has(P.StatusBarItems):
                ReadStatusBarItems(element, instance);
                return;
            case "Items" when instance.Class.Has(P.TreeItems):
                instance.Set(P.TreeItems, ReadTreeItems(element, instance));
                return;
            case "Tabs" when instance.Class.Has(P.Tabs):
                ReadTabs(element, instance);
                return;
            case "ListImages" when instance.Class.Has(P.ListImages):
                ReadListImages(element, instance);
                return;
            case "Columns" when instance.Class.Has(P.Columns):
                ReadColumns(element, instance);
                return;
            case "UnmodelledProperties":
                foreach (var property in element.Elements())
                {
                    if (property.Name == ns + "UnmodelledProperty")
                        instance.UnmodelledProperties.Add(new UnmodelledProperty((string?)property.Attribute("Name") ?? "", (string?)property.Attribute("Text") ?? ""));
                    else
                        Unmodelled(property, instance);
                }

                return;
            case "ControlLibraries" when instance.Class.Kind == ComponentKind.Root:
                ReadControlLibraries(element, instance);
                return;
        }

        // Any other property written as an element holds its value as text, such as a caption of several lines.
        if (element.HasElements)
            Unmodelled(element, instance);
        else
            ReadValue(instance, name, TextOf(element.Value, element), element);
    }

    private void ReadFont(XElement element, ComponentInstance instance)
    {
        var font = element.Elements().SingleOrDefaultIfMany();
        if (font?.Name == ns + "Font" && ReadFont(Item(font), inParts: format == FormFormat.V2026_1) is { } value)
            // A root has no container, and what it leaves out is the default.
            instance.Set(P.Font, instance.Class.Kind == ComponentKind.Root ? value with { Inherited = FormFontParts.None } : value);
        else
            Invalid(instance, P.Font.Name, element.ToString(SaveOptions.DisableFormatting), element);
    }

    // A font a document writes, or null where it is not one. In parts, as the format 2026.1 has it, each attribute left out is inherited; else the name and the
    // size are written, and any other left out is the default.
    internal static FormFont? ReadFont(XElement font, bool inParts = false)
    {
        var name = (string?)font.Attribute("Name") ?? (inParts ? FormFont.Default.Name : null);
        var size = inParts ? FormFont.Default.Size : 0;
        if (string.IsNullOrEmpty(name) || !Optional(font, "Size", ref size) || size <= 0)
            return null;
        int weight = FormFont.NormalWeight, charset = 0;
        bool italic = false, underline = false, strikethrough = false;
        var read = Optional(font, "Weight", ref weight) && weight is >= 0 and <= 1000
            && Optional(font, "Charset", ref charset) && charset is >= 0 and <= 255
            && Optional(font, "Italic", ref italic) && Optional(font, "Underline", ref underline) && Optional(font, "Strikethrough", ref strikethrough);
        if (!read)
            return null;
        var inherited = inParts
            ? FormXamlValues.FontAttributes(FormFont.Default).Where(a => font.Attribute(a.Name) is null).Aggregate(FormFontParts.None, (parts, a) => parts | a.Part)
            : FormFontParts.None;
        return new FormFont(name, size, weight, italic, underline, strikethrough, charset) { Inherited = inherited };
    }

    // An attribute that may be left out, keeping the value given; false where it is written and cannot be read.
    private static bool Optional<T>(XElement element, string name, ref T value)
    {
        if (element.Attribute(name) is not { } attribute)
            return true;
        if (!FormXamlValues.TryParse(typeof(T), attribute.Value, out var read))
            return false;
        value = (T)read!;
        return true;
    }

    // One ListItem for each item, with its Text, and its Name, Tag, Value and Icon where it has them. An icon that is not one, or a name
    // another item has, is kept as text. An older version wrote an ItemData, a Long left out where it was 0, for the Value; one before it wrote
    // the items as a List of Item elements, with an ItemData and an ItemIcon.
    private void ReadItems(XElement element, ComponentInstance instance, bool former)
    {
        written?.Invoke(instance, P.Items, element);
        // Where the file has both, the new name wins, whichever is first.
        if (former && instance.IsSet(P.Items))
            return;
        var iconName = former ? "ItemIcon" : "Icon";
        var items = new List<ListItem>();
        var data = new List<int>();
        foreach (var written in element.Elements())
        {
            if (written.Name != ns + (former ? "Item" : "ListItem"))
            {
                Unmodelled(written, instance);
                continue;
            }

            Item(written);
            var index = items.Count;
            string Kept(string name) => former ? $"{name}({index})" : $"Items({index}).{name}";
            var item = new ListItem((string?)written.Attribute("Text") ?? "");
            if (!former)
            {
                item = item with { Tag = (string?)written.Attribute("Tag") ?? "" };
                if (written.Attribute("Name") is { Value.Length: > 0 } name)
                {
                    if (items.Any(i => string.Equals(i.Name, name.Value, StringComparison.OrdinalIgnoreCase)))
                        Invalid(instance, Kept("Name"), name.Value, name);
                    else
                        item = item with { Name = name.Value };
                }

                if (written.Attribute("Value") is { } value)
                    item = item with { Value = FormXamlValues.ParseItemValue(value.Value) };
            }

            var number = 0;
            if (format == FormFormat.Former && written.Attribute("ItemData") is { } itemData
                && !int.TryParse(itemData.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                Invalid(instance, Kept("ItemData"), itemData.Value, itemData);
            data.Add(number);

            if (written.Attribute(iconName) is { } itemIcon)
            {
                if (FormXamlValues.IsPicturePath(itemIcon.Value, format))
                    item = item with { Icon = OpenPicture(itemIcon.Value, instance, Kept(iconName), itemIcon), IconPath = itemIcon.Value };
                else if (FormXamlValues.ParsePicture(itemIcon.Value) is { } icon)
                    item = item with { Icon = icon };
                else
                    Invalid(instance, Kept(iconName), itemIcon.Value, itemIcon);
            }

            items.Add(item);
        }

        instance.Set(P.Items, ListItem.WithItemData(items, data));
    }

    // One StatusBarItem for each item, with the members it has. A value that is not one, or a name another item has, is reported and
    // left at its default.
    private void ReadStatusBarItems(XElement element, ComponentInstance instance)
    {
        var items = new List<StatusBarItem>();
        foreach (var written in element.Elements())
        {
            if (written.Name != ns + "StatusBarItem")
            {
                Unmodelled(written, instance);
                continue;
            }

            Item(written);
            T Value<T>(string member, T byDefault, Func<T, bool>? isValid = null) =>
                Member(written, member, byDefault, $"Items({items.Count})", instance, isValid);
            var icon = written.Attribute("Icon") is { } at && FormXamlValues.IsPicturePath(at.Value, format) ? at : null;
            items.Add(new StatusBarItem
            {
                Name = Value("Name", "", name => name.Length == 0 || !items.Any(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase))),
                Caption = Value("Caption", ""),
                ToolTipText = Value("ToolTipText", ""),
                Tag = Value("Tag", ""),
                Enabled = Value("Enabled", true),
                Visible = Value("Visible", true),
                Width = Value("Width", StatusBarItem.DefaultWidth, width => width >= 0),
                AutoSize = Value("AutoSize", false),
                Spring = Value("Spring", false),
                Alignment = Value("Alignment", TextAlignment.LeftJustify, Enum.IsDefined),
                Icon = icon is null ? Value<byte[]?>("Icon", null) : OpenPicture(icon.Value, instance, $"Items({items.Count}).Icon", icon),
                IconPath = icon?.Value,
            });
        }

        instance.Set(P.StatusBarItems, items);
    }

    // One TreeItem for each item, with the members it has and the items under it. A value that is not one, or a name another item of the tree has,
    // is reported and left at its default. An item nested too deep is kept as text.
    private ImmutableList<TreeItem> ReadTreeItems(XElement element, ComponentInstance instance)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Its own stack, of the items the current ones are under: a file can nest items deeper than calls can.
        var above = new Stack<(IEnumerator<XElement> Written, TreeItem? Under, ImmutableList<TreeItem>.Builder Items)>();
        (IEnumerator<XElement> Written, TreeItem? Under, ImmutableList<TreeItem>.Builder Items) current = Start(element, null);
        while (true)
        {
            if (!current.Written.MoveNext())
            {
                var items = current.Items.ToImmutable();
                if (current.Under is not { } under)
                    return items;
                current = above.Pop();
                current.Items.Add(under with { Items = items });
                continue;
            }

            var written = current.Written.Current;
            if (written.Name != ns + "TreeItem" || above.Count >= FormXaml.MaxNestingDepth)
            {
                Unmodelled(written, instance);
                continue;
            }

            Item(written);
            var item = new TreeItem((string?)written.Attribute("Text") ?? "")
            {
                Name = Member(written, "Name", "", Place, instance, name => name.Length == 0 || names.Add(name)),
                Tag = (string?)written.Attribute("Tag") ?? "",
                Expanded = Member(written, "Expanded", false, Place, instance),
            };
            if (written.Attribute("Value") is { } value)
                item = item with { Value = FormXamlValues.ParseItemValue(value.Value) };
            above.Push(current);
            current = Start(written, item);
        }

        static (IEnumerator<XElement>, TreeItem?, ImmutableList<TreeItem>.Builder) Start(XElement element, TreeItem? item)
            => (element.Elements().GetEnumerator(), item, ImmutableList.CreateBuilder<TreeItem>());

        // Where the item being read is: its index at each level, from the top.
        string Place() => string.Join('.', above.Reverse().Append(current).Select(level => $"Items({level.Items.Count})"));
    }

    // One Tab for each tab, with its Name and Caption, and its ToolTipText, Enabled, Visible and Tag where it has them. A tab with no
    // name, or with another tab's, is kept as text, and so is a value that is not one.
    private void ReadTabs(XElement element, ComponentInstance instance)
    {
        var tabs = new List<Tab>();
        foreach (var item in element.Elements())
        {
            var name = item.Name == ns + "Tab" ? (string?)Item(item).Attribute("Name") : null;
            if (string.IsNullOrEmpty(name)
                || tabs.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                Unmodelled(item, instance);
                continue;
            }

            var index = tabs.Count;
            tabs.Add(new Tab(name, (string?)item.Attribute("Caption") ?? "")
            {
                ToolTipText = (string?)item.Attribute("ToolTipText") ?? "",
                Enabled = Member(item, "Enabled", true, $"Tabs({index})", instance),
                Visible = Member(item, "Visible", true, $"Tabs({index})", instance),
                Tag = (string?)item.Attribute("Tag") ?? "",
            });
        }

        instance.Set(P.Tabs, [.. tabs]);
    }

    // A member of a tab, of an item of a StatusBar or a tree, or of a picture: its default where it is not written, or is not a value of its own.
    private T Member<T>(XElement item, string name, T byDefault, string place, ComponentInstance instance, Func<T, bool>? isValid = null)
        => Member(item, name, byDefault, () => place, instance, isValid);

    // The same, with a place that is worked out only for a value that is reported.
    private T Member<T>(XElement item, string name, T byDefault, Func<string> place, ComponentInstance instance, Func<T, bool>? isValid = null)
    {
        var value = byDefault;
        if (Optional(item, name, ref value) && isValid?.Invoke(value) != false)
            return value;
        Invalid(instance, $"{place()}.{name}", item.Attribute(name)!.Value, item.Attribute(name)!);
        return byDefault;
    }

    // One ListImage for each picture, with its Picture, and its Name and Tag where it has them. A ListImage with no picture, or one that
    // is not a picture's bytes, is kept as text. A name another one has is reported, and left at its default. An older version wrote the
    // Name as Key.
    private void ReadListImages(XElement element, ComponentInstance instance)
    {
        var images = new List<ListImage>();
        foreach (var item in element.Elements())
        {
            var attribute = item.Name == ns + "ListImage" ? Item(item).Attribute("Picture") : null;
            var path = attribute is not null && FormXamlValues.IsPicturePath(attribute.Value, format) ? attribute.Value : null;
            // A file that gives no picture leaves the item at its place, so that a program finds the others by their index.
            var picture = path is not null ? OpenPicture(path, instance, $"ListImages({images.Count}).Picture", attribute!) ?? []
                : attribute is not null ? FormXamlValues.ParsePicture(attribute.Value) : null;
            if (picture is null || path is null && picture.Length == 0)
            {
                Unmodelled(item, instance);
                continue;
            }

            images.Add(new ListImage(picture)
            {
                PicturePath = path,
                Name = Member(item, format == FormFormat.Former && item.Attribute("Name") is null ? "Key" : "Name", "", $"ListImages({images.Count})", instance,
                    name => name.Length == 0 || !images.Any(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase))),
                Tag = (string?)item.Attribute("Tag") ?? "",
            });
        }

        instance.Set(P.ListImages, [.. images]);
    }

    // One Column for each column, with its Name, Caption, Alignment, Width and Tag where it has them. A column with another column's name is kept as text, and a value that is not one is reported and left at its default.
    private void ReadColumns(XElement element, ComponentInstance instance)
    {
        var columns = new List<Column>();
        foreach (var item in element.Elements())
        {
            var name = item.Name == ns + "Column" ? (string?)Item(item).Attribute("Name") ?? "" : null;
            if (name is null
                || name.Length > 0 && columns.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                Unmodelled(item, instance);
                continue;
            }

            var index = columns.Count;
            var alignment = TextAlignment.LeftJustify;
            var width = 0d;
            if (!Optional(item, "Alignment", ref alignment) || !Enum.IsDefined(alignment))
            {
                Invalid(instance, $"Columns({index}).Alignment", (string?)item.Attribute("Alignment") ?? "", item);
                alignment = TextAlignment.LeftJustify;
            }

            if (!Optional(item, "Width", ref width) || width < 0)
            {
                Invalid(instance, $"Columns({index}).Width", (string?)item.Attribute("Width") ?? "", item);
                width = 0;
            }

            columns.Add(new Column((string?)item.Attribute("Caption") ?? "")
            {
                Name = name,
                Alignment = alignment,
                Width = width,
                Tag = (string?)item.Attribute("Tag") ?? "",
            });
        }

        instance.Set(P.Columns, [.. columns]);
    }

    private void ReadControlLibraries(XElement element, ComponentInstance instance)
    {
        foreach (var library in element.Elements())
        {
            if (library.Name != ns + "ControlLibrary")
            {
                Unmodelled(library, instance);
                continue;
            }

            if (Guid.TryParse((string?)library.Attribute("Id"), out var id) && (string?)library.Attribute("Version") is { } version
                && (string?)library.Attribute("FileName") is { } fileName)
                form!.ControlLibraries.Add(new ControlLibraryReference(id, version, fileName));
            else
                Invalid(instance, "ControlLibraries", library.ToString(SaveOptions.DisableFormatting), library);
        }
    }

    // An element the format does not have in this place: reported, and kept as the component's text. A panel is reserved, wherever it is reached.
    private void Unmodelled(XElement element, ComponentInstance instance)
    {
        diagnostics.Add(K.UnmodelledElement, LineOf(element), element.Name.ToString());
        Keep(element, element.Name.ToString(), (string?)element.Attribute("Name") ?? "", instance);
    }

    private static void Keep(XElement element, string typeName, string name, ComponentInstance instance)
    {
        var holder = HolderFor(instance);
        holder.UnmodelledContents.Add(new UnmodelledComponent(typeName, name, holder.Arranged.Count, element.ToString(SaveOptions.DisableFormatting)));
    }

    // A class of the catalog, by its name without its library, such as CommandButton.
    private static ComponentClass? ClassOf(string name) =>
        name.Contains('.') ? null : ComponentClasses.ByTypeName("RDForms." + name) is { } found && found.ClassName == name ? found : null;

    private static int LineOf(XObject element) => element is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : 0;
}

internal static class XElementSequence
{
    // The one element of a sequence, or null where it has none or several.
    public static XElement? SingleOrDefaultIfMany(this IEnumerable<XElement> elements)
    {
        XElement? found = null;
        foreach (var element in elements)
        {
            if (found is not null)
                return null;
            found = element;
        }

        return found;
    }
}
