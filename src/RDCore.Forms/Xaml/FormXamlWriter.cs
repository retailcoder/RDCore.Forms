using System.Globalization;
using System.Xml;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Xaml;

// Writes the model as a document: what FormXamlReader reads back.
internal static class FormXamlWriter
{
    private const string Ns = FormXaml.Namespace;

    public static void Write(XmlWriter writer, FormDefinition form, bool wholePixels = false)
    {
        // A document holds a form of RDForms: a VB6 form's Lines in a Frame are in twips, and the document's in pixels. The form given stays.
        var isVB6 = form.Root.CodeUnit == CodeUnit.VB6;
        if (isVB6 || wholePixels)
        {
            form = form.Copy();
            if (isVB6)
                form.LinesFromTwips();
            if (wholePixels)
                WholePixels.Round(form);
        }

        var root = form.Root;
        writer.WriteStartElement(root.Class.ClassName, Ns);
        writer.WriteAttributeString("FormatVersion", FormXaml.FormatVersion.ToString(CultureInfo.InvariantCulture));
        WriteAttributes(writer, root);
        if (form.ControlLibraries.Count > 0)
        {
            writer.WriteStartElement($"{root.Class.ClassName}.ControlLibraries", Ns);
            foreach (var library in form.ControlLibraries)
            {
                writer.WriteStartElement("ControlLibrary", Ns);
                writer.WriteAttributeString("Id", library.Id.ToString("B").ToUpperInvariant());
                writer.WriteAttributeString("Version", library.Version);
                writer.WriteAttributeString("FileName", library.FileName);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        WriteContents(writer, root);
    }

    // A component whose start tag is written: the components it holds, and the kept ones among them, each at the place it was read at.
    private sealed class Open(ComponentInstance component)
    {
        public ComponentInstance Component { get; } = component;
        public List<UnmodelledComponent> Kept { get; } = [.. component.UnmodelledContents.OrderBy(c => c.Position)];
        public int NextContent { get; set; }
        public int NextKept { get; set; }
    }

    // The property elements and the contents of a component whose start tag is written, and its end tag: depth first, on an explicit
    // stack, so that a deep nesting costs no call stack.
    private static void WriteContents(XmlWriter writer, ComponentInstance top)
    {
        var pending = new Stack<Open>();
        WritePropertyElements(writer, top);
        pending.Push(new Open(top));
        while (pending.TryPeek(out var open))
        {
            var contents = open.Component.Contents;
            if (open.NextKept < open.Kept.Count && (open.NextContent >= contents.Count || open.Kept[open.NextKept].Position <= open.NextContent))
            {
                WriteKept(writer, open.Kept[open.NextKept++]);
            }
            else if (open.NextContent < contents.Count)
            {
                var component = contents[open.NextContent++];
                writer.WriteStartElement(component.Class.ClassName, Ns);
                WriteAttributes(writer, component);
                WritePropertyElements(writer, component);
                pending.Push(new Open(component));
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
    private static void WriteAttributes(XmlWriter writer, ComponentInstance component)
    {
        writer.WriteAttributeString("Name", component.Name);
        if (component.Index is { } index)
            writer.WriteAttributeString("Index", index.ToString(CultureInfo.InvariantCulture));
        foreach (var property in component.Class.Properties)
        {
            if (!property.RunTimeOnly && component.IsSet(property) && FormXamlValues.Format(property.ValueType, component.GetBoxed(property)) is { } text)
                writer.WriteAttributeString(property.Name, text);
        }
    }

    // The font, the list, the tabs, and the properties the model does not have.
    private static void WritePropertyElements(XmlWriter writer, ComponentInstance component)
    {
        var owner = component.Class.ClassName;
        if (component.IsSet(P.Font))
        {
            var font = component.Get(P.Font);
            writer.WriteStartElement($"{owner}.Font", Ns);
            writer.WriteStartElement("Font", Ns);
            writer.WriteAttributeString("Name", font.Name);
            writer.WriteAttributeString("Size", FormXamlValues.Format(font.Size));
            if (font.Weight != FormFont.NormalWeight)
                writer.WriteAttributeString("Weight", FormXamlValues.Format(font.Weight));
            if (font.Italic)
                writer.WriteAttributeString("Italic", "True");
            if (font.Underline)
                writer.WriteAttributeString("Underline", "True");
            if (font.Strikethrough)
                writer.WriteAttributeString("Strikethrough", "True");
            if (font.Charset != 0)
                writer.WriteAttributeString("Charset", FormXamlValues.Format(font.Charset));
            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        if (component.Class.Has(P.Items) && component.IsSet(P.Items))
            WriteItems(writer, component, owner);

        if (component.Class.Has(P.StatusBarItems) && component.IsSet(P.StatusBarItems))
            WriteStatusBarItems(writer, component, owner);

        if (component.Class.Has(P.TreeItems) && component.IsSet(P.TreeItems))
        {
            writer.WriteStartElement($"{owner}.Items", Ns);
            WriteTreeItems(writer, component.Get(P.TreeItems));
            writer.WriteEndElement();
        }

        if (component.Class.Has(P.Tabs) && component.IsSet(P.Tabs))
            WriteTabs(writer, component, owner);

        if (component.Class.Has(P.ListImages) && component.IsSet(P.ListImages))
            WriteListImages(writer, component, owner);

        if (component.Class.Has(P.Columns) && component.IsSet(P.Columns))
            WriteColumns(writer, component, owner);

        if (component.UnmodelledProperties.Count > 0)
        {
            writer.WriteStartElement($"{owner}.UnmodelledProperties", Ns);
            foreach (var property in component.UnmodelledProperties)
            {
                writer.WriteStartElement("UnmodelledProperty", Ns);
                writer.WriteAttributeString("Name", property.Name);
                writer.WriteAttributeString("Text", property.Text);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }
    }

    // A member of an item, a tab, a picture or a column, where it is not the default.
    private static void WriteMember<T>(XmlWriter writer, string name, T value, T byDefault) where T : notnull
    {
        if (!value.Equals(byDefault))
            writer.WriteAttributeString(name, FormXamlValues.Format(value));
    }

    // One ListItem for each item, with its Text, and its other members where they are not an item's defaults.
    private static void WriteItems(XmlWriter writer, ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Items", Ns);
        foreach (var item in component.Get(P.Items))
        {
            writer.WriteStartElement("ListItem", Ns);
            WriteTextItem(writer, item);
            if (item.Icon is { } icon)
                writer.WriteAttributeString("Icon", Convert.ToBase64String(icon));
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One TreeItem for each item, with its Text, its other members where they are not an item's defaults, and the items under it.
    private static void WriteTreeItems(XmlWriter writer, IReadOnlyList<TreeItem> items)
    {
        var open = 0;
        foreach (var (item, _, _, depth) in TreeItem.Everything(items))
        {
            for (; open > depth; open--)
                writer.WriteEndElement();
            writer.WriteStartElement("TreeItem", Ns);
            WriteTextItem(writer, item);
            WriteMember(writer, "Expanded", item.Expanded, false);
            open++;
        }

        for (; open > 0; open--)
            writer.WriteEndElement();
    }

    private static void WriteTextItem(XmlWriter writer, TextItem item)
    {
        writer.WriteAttributeString("Text", item.Text);
        WriteMember(writer, "Name", item.Name, "");
        WriteMember(writer, "Tag", item.Tag, "");
        if (item.HasOwnValue)
            writer.WriteAttributeString("Value", item.Value.ToText(CultureInfo.InvariantCulture));
    }

    // One StatusBarItem for each item, with its Caption, and its other members where they are not an item's defaults.
    private static void WriteStatusBarItems(XmlWriter writer, ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Items", Ns);
        foreach (var item in component.Get(P.StatusBarItems))
        {
            writer.WriteStartElement("StatusBarItem", Ns);
            WriteMember(writer, "Name", item.Name, "");
            writer.WriteAttributeString("Caption", item.Caption);
            WriteMember(writer, "ToolTipText", item.ToolTipText, "");
            WriteMember(writer, "Tag", item.Tag, "");
            WriteMember(writer, "Enabled", item.Enabled, true);
            WriteMember(writer, "Visible", item.Visible, true);
            WriteMember(writer, "Width", item.Width, StatusBarItem.DefaultWidth);
            WriteMember(writer, "AutoSize", item.AutoSize, false);
            WriteMember(writer, "Spring", item.Spring, false);
            WriteMember(writer, "Alignment", item.Alignment, TextAlignment.LeftJustify);
            if (item.Icon is { } icon)
                writer.WriteAttributeString("Icon", Convert.ToBase64String(icon));
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One Tab for each tab, with its Name and Caption, and its other properties where they are not a tab's defaults.
    private static void WriteTabs(XmlWriter writer, ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Tabs", Ns);
        foreach (var tab in component.Get(P.Tabs))
        {
            writer.WriteStartElement("Tab", Ns);
            writer.WriteAttributeString("Name", tab.Name);
            writer.WriteAttributeString("Caption", tab.Caption);
            WriteMember(writer, "ToolTipText", tab.ToolTipText, "");
            WriteMember(writer, "Enabled", tab.Enabled, true);
            WriteMember(writer, "Visible", tab.Visible, true);
            WriteMember(writer, "Tag", tab.Tag, "");
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One ListImage for each picture, with its Picture, and its Name and Tag where it has them.
    private static void WriteListImages(XmlWriter writer, ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.ListImages", Ns);
        foreach (var image in component.Get(P.ListImages))
        {
            writer.WriteStartElement("ListImage", Ns);
            writer.WriteAttributeString("Picture", Convert.ToBase64String(image.Picture));
            WriteMember(writer, "Name", image.Name, "");
            WriteMember(writer, "Tag", image.Tag, "");
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    // One Column for each column, with its members where they are not a column's defaults.
    private static void WriteColumns(XmlWriter writer, ComponentInstance component, string owner)
    {
        writer.WriteStartElement($"{owner}.Columns", Ns);
        foreach (var column in component.Get(P.Columns))
        {
            writer.WriteStartElement("Column", Ns);
            WriteMember(writer, "Name", column.Name, "");
            WriteMember(writer, "Caption", column.Caption, "");
            WriteMember(writer, "Alignment", column.Alignment, TextAlignment.LeftJustify);
            WriteMember(writer, "Width", column.Width, 0d);
            WriteMember(writer, "Tag", column.Tag, "");
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    private static void WriteKept(XmlWriter writer, UnmodelledComponent kept)
    {
        writer.WriteStartElement("UnmodelledComponent", Ns);
        writer.WriteAttributeString("TypeName", kept.TypeName);
        writer.WriteAttributeString("Name", kept.Name);
        writer.WriteString(kept.Text);
        writer.WriteEndElement();
    }
}
