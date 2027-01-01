using System.Globalization;
using System.Xml;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Xaml;

// Writes the model as a document: what FormXamlReader reads back.
internal sealed class FormXamlWriter
{
    private readonly XmlWriter writer;
    private readonly FormFormat format;
    private readonly string ns;

    private FormXamlWriter(XmlWriter writer, FormFormat format)
    {
        this.writer = writer;
        this.format = format;
        ns = format == FormFormat.V2026_1 ? FormXaml.Namespace2026_1 : FormXaml.Namespace;
    }

    // newFormat is the format a VB6 form that is not ported is written in: it has no document's, and is written as a new form. Any other keeps its own.
    public static void Write(XmlWriter writer, FormDefinition form, FormFormat newFormat, bool wholePixels = false, PortedFormCode? code = null)
    {
        var isVB6 = form.Format == FormFormat.VB6;
        var format = isVB6 ? newFormat : form.Format;
        if (isVB6 || wholePixels)
        {
            // The form given stays.
            var copy = form.Copy();
            var copies = form.Components.Zip(copy.Components).ToDictionary(pair => pair.First, pair => pair.Second);
            if (isVB6)
            {
                // A ported form looks as before: it is light, whatever the desktop's theme.
                if (copy.Root.Class.Has(Properties.Theme) && !copy.Root.IsSet(Properties.Theme))
                    copy.Root.Set(Properties.Theme, FormTheme.Light);
                // A document holds a form of RDForms: a VB6 form's Lines in a Frame are in twips, and the document's in pixels.
                copy.LinesFromTwips();
                if (format == FormFormat.V2026_1)
                    FormUpgrade.Apply(copy, LegacyStack.FirstOnTopInTwoPlanes, [.. (code?.AlignedControls ?? []).Select(control => copies[control])]);
            }
            if (format == FormFormat.V2026_1)
            {
                foreach (var (container, property) in code?.AssignedProperties ?? [])
                    FormUpgrade.KeepFrom(copies[container], property);
            }
            if (wholePixels)
                WholePixels.Round(copy);
            form = copy;
        }

        new FormXamlWriter(writer, format).Write(form);
    }

    private void Write(FormDefinition form)
    {
        var root = form.Root;
        writer.WriteStartElement(root.Class.ClassName, ns);
        // The namespace is the root's first attribute in 2026.1, and the last one in a former document, where the XML writer puts it.
        if (format == FormFormat.V2026_1)
            writer.WriteAttributeString("xmlns", ns);
        else
            writer.WriteAttributeString("FormatVersion", FormXaml.FormatVersion.ToString(CultureInfo.InvariantCulture));
        WriteAttributes(root);
        if (form.ListsFrontToBack)
            writer.WriteAttributeString(FormXaml.ControlsOrder, FormXaml.FrontToBack);
        if (form.ControlLibraries.Count > 0)
        {
            writer.WriteStartElement($"{root.Class.ClassName}.ControlLibraries", ns);
            foreach (var library in form.ControlLibraries)
            {
                writer.WriteStartElement("ControlLibrary", ns);
                writer.WriteAttributeString("Id", library.Id.ToString("B").ToUpperInvariant());
                writer.WriteAttributeString("Version", library.Version);
                writer.WriteAttributeString("FileName", library.FileName);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        WriteContents(root);
    }

    // A component whose start tag is written: the components and the panels it holds, and the kept ones among them, each at the place it was read at.
    private sealed class Open(IReadOnlyList<ComponentInstance> contents, IEnumerable<UnmodelledComponent> kept)
    {
        public IReadOnlyList<ComponentInstance> Contents { get; } = contents;
        public List<UnmodelledComponent> Kept { get; } = [.. kept.OrderBy(c => c.Position)];
        public int NextContent { get; set; }
        public int NextKept { get; set; }

        public static Open Of(ComponentInstance component)
        {
            if (component.IsOwnArea)
            {
                // It has all that its holder holds but the menu items, which no panel holds.
                var held = component.Container!.Arranged;
                return new([.. held.Where(child => !IsMenu(child))], component.Container.UnmodelledContents
                    .Select(kept => kept with { Position = held.Take(kept.Position).Count(child => !IsMenu(child)) }));
            }
            if (component.OwnArea is { } area)
                return new([.. component.Arranged.TakeWhile(IsMenu), area, .. component.Arranged.SkipWhile(IsMenu).Where(IsMenu)], []);
            return new(component.Arranged, component.UnmodelledContents);
        }

        private static bool IsMenu(ComponentInstance component) => component.Class.Kind == ComponentKind.Menu;
    }

    // The property elements and the contents of a component whose start tag is written, and its end tag: depth first, on an explicit
    // stack, so that a deep nesting costs no call stack.
    private void WriteContents(ComponentInstance top)
    {
        var pending = new Stack<Open>();
        WritePropertyElements(top);
        pending.Push(Open.Of(top));
        while (pending.TryPeek(out var open))
        {
            var contents = open.Contents;
            if (open.NextKept < open.Kept.Count && (open.NextContent >= contents.Count || open.Kept[open.NextKept].Position <= open.NextContent))
            {
                WriteKept(open.Kept[open.NextKept++]);
            }
            else if (open.NextContent < contents.Count)
            {
                var component = contents[open.NextContent++];
                writer.WriteStartElement(component.Class.ClassName, ns);
                WriteAttributes(component);
                WritePropertyElements(component);
                pending.Push(Open.Of(component));
            }
            else
            {
                writer.WriteEndElement();
                pending.Pop();
            }
        }
    }

    // The name, the index, and each property set that is written as text, in the order of the class's properties. A property only a
    // running program sets is not the form's.
    private void WriteAttributes(ComponentInstance component)
    {
        if (!component.IsUnnamed)
            WriteValue("Name", component.Name);
        if (component.Index is { } index)
            WriteValue("Index", index.ToString(CultureInfo.InvariantCulture));
        if (component.ControlsIndex is { } listed)
            WriteValue(FormXaml.ControlsIndex, listed.ToString(CultureInfo.InvariantCulture));
        foreach (var property in component.Class.Properties)
        {
            if (FormXamlValues.AttributeOf(component, property) is { } text)
                WriteValue(property.Name, text);
        }
    }

    // The font, the list, the tabs, and the properties the model does not have.
    private void WritePropertyElements(ComponentInstance component)
    {
        var owner = component.Class.ClassName;
        if (component.IsSet(P.Font))
        {
            writer.WriteStartElement($"{owner}.Font", ns);
            writer.WriteStartElement("Font", ns);
            var font = component.HeldFont(P.Font)!.Value;
            // A part a control of a 2026.1 form leaves out is its container's.
            foreach (var (_, name, value) in FormXamlValues.FontAttributes(font, format != FormFormat.V2026_1 || component.Class.Kind == ComponentKind.Root))
            {
                if (value is not null)
                    WriteValue(name, value);
            }
            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        if (component.Class.Has(P.Items) && component.IsSet(P.Items))
            WriteItems(component, owner);

        if (component.Class.Has(P.StatusBarItems) && component.IsSet(P.StatusBarItems))
            WriteStatusBarItems(component, owner);

        if (component.Class.Has(P.TreeItems) && component.IsSet(P.TreeItems))
        {
            writer.WriteStartElement($"{owner}.Items", ns);
            WriteTreeItems(component.Get(P.TreeItems));
            writer.WriteEndElement();
        }

        if (component.Class.Has(P.Tabs) && component.IsSet(P.Tabs))
            WriteTabs(component, owner);

        if (component.Class.Has(P.ListImages) && component.IsSet(P.ListImages))
            WriteListImages(component, owner);

        if (component.Class.Has(P.Columns) && component.IsSet(P.Columns))
            WriteColumns(component, owner);

        if (component.UnmodelledProperties.Count > 0)
        {
            writer.WriteStartElement($"{owner}.UnmodelledProperties", ns);
            foreach (var property in component.UnmodelledProperties)
            {
                writer.WriteStartElement("UnmodelledProperty", ns);
                writer.WriteAttributeString("Name", property.Name);
                writer.WriteAttributeString("Text", property.Text);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }
    }

    // The value of an attribute of a component or of an item, which in 2026.1 has {} before a { that is only text. What is kept as text, and the
    // GUID of a control library, are not such values.
    private void WriteValue(string name, string? value) => writer.WriteAttributeString(name, value is null ? null : FormXamlValues.Escaped(value, format));

    // A member of an item, a tab, a picture or a column, where it is not the default.
    private void WriteMember<T>(string name, T value, T byDefault) where T : notnull
    {
        if (!value.Equals(byDefault))
            WriteValue(name, FormXamlValues.Format(value));
    }

    // One ListItem for each item, with its Text, and its other members where they are not an item's defaults.
    private void WriteItems(ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Items", ns);
        foreach (var item in component.Get(P.Items))
        {
            writer.WriteStartElement("ListItem", ns);
            WriteTextItem(item);
            if (FormXamlValues.FormatPicture(item.IconPath, item.Icon) is { } icon)
                WriteValue("Icon", icon);
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One TreeItem for each item, with its Text, its other members where they are not an item's defaults, and the items under it.
    private void WriteTreeItems(IReadOnlyList<TreeItem> items)
    {
        var open = 0;
        foreach (var (item, _, _, depth) in TreeItem.Everything(items))
        {
            for (; open > depth; open--)
                writer.WriteEndElement();
            writer.WriteStartElement("TreeItem", ns);
            WriteTextItem(item);
            WriteMember("Expanded", item.Expanded, false);
            open++;
        }

        for (; open > 0; open--)
            writer.WriteEndElement();
    }

    private void WriteTextItem(TextItem item)
    {
        WriteValue("Text", item.Text);
        WriteMember("Name", item.Name, "");
        WriteMember("Tag", item.Tag, "");
        if (item.HasOwnValue)
            WriteValue("Value", FormXamlValues.FormatItemValue(item.Value));
    }

    // One StatusBarItem for each item, with its Caption, and its other members where they are not an item's defaults.
    private void WriteStatusBarItems(ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Items", ns);
        foreach (var item in component.Get(P.StatusBarItems))
        {
            writer.WriteStartElement("StatusBarItem", ns);
            WriteMember("Name", item.Name, "");
            WriteValue("Caption", item.Caption);
            WriteMember("ToolTipText", item.ToolTipText, "");
            WriteMember("Tag", item.Tag, "");
            WriteMember("Enabled", item.Enabled, true);
            WriteMember("Visible", item.Visible, true);
            WriteMember("Width", item.Width, StatusBarItem.DefaultWidth);
            WriteMember("AutoSize", item.AutoSize, false);
            WriteMember("Spring", item.Spring, false);
            WriteMember("Alignment", item.Alignment, TextAlignment.LeftJustify);
            if (FormXamlValues.FormatPicture(item.IconPath, item.Icon) is { } icon)
                WriteValue("Icon", icon);
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One Tab for each tab, with its Name and Caption, and its other properties where they are not a tab's defaults.
    private void WriteTabs(ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Tabs", ns);
        foreach (var tab in component.Get(P.Tabs))
        {
            writer.WriteStartElement("Tab", ns);
            WriteValue("Name", tab.Name);
            WriteValue("Caption", tab.Caption);
            WriteMember("ToolTipText", tab.ToolTipText, "");
            WriteMember("Enabled", tab.Enabled, true);
            WriteMember("Visible", tab.Visible, true);
            WriteMember("Tag", tab.Tag, "");
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One ListImage for each picture, with its Picture, and its Name and Tag where it has them.
    private void WriteListImages(ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.ListImages", ns);
        foreach (var image in component.Get(P.ListImages))
        {
            writer.WriteStartElement("ListImage", ns);
            WriteValue("Picture", FormXamlValues.FormatPicture(image.PicturePath, image.Picture));
            WriteMember("Name", image.Name, "");
            WriteMember("Tag", image.Tag, "");
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One Column for each column, with its members where they are not a column's defaults.
    private void WriteColumns(ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Columns", ns);
        foreach (var column in component.Get(P.Columns))
        {
            writer.WriteStartElement("Column", ns);
            WriteMember("Name", column.Name, "");
            WriteMember("Caption", column.Caption, "");
            WriteMember("Alignment", column.Alignment, TextAlignment.LeftJustify);
            WriteMember("Width", column.Width, 0d);
            WriteMember("Tag", column.Tag, "");
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    private void WriteKept(UnmodelledComponent kept)
    {
        writer.WriteStartElement("UnmodelledComponent", ns);
        writer.WriteAttributeString("TypeName", kept.TypeName);
        writer.WriteAttributeString("Name", kept.Name);
        writer.WriteString(kept.Text);
        writer.WriteEndElement();
    }
}
