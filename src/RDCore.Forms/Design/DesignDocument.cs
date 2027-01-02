using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Design;

// A form's document as a designer needs it: the form that the reader makes of it, and what in the text wrote each part of it.
internal sealed class DesignDocument
{
    private readonly Dictionary<ComponentInstance, XElement> elements = [];
    private readonly Dictionary<(ComponentInstance, PropertyDefinition), List<XObject>> written = [];
    private readonly Dictionary<XElement, ComponentInstance> panels = [];
    private XElement root = null!;

    private int version;
    private IReadOnlyList<FormerTabStrip> tabStrips = [];

    private DesignDocument(string text)
    {
        Text = text;
        Lines = FormXamlText.LineStarts(text);
    }

    public string Text { get; }

    public int[] Lines { get; }

    public FormDefinition Form { get; private set; } = null!;

    // The components in the document's order, the form's root first, with the panels without a name that a designer numbers.
    public List<ComponentInstance> Components { get; } = [];

    // The form as an edit reads it: each TabStrip of an older version is the MultiPage it is shown as in the text too, which is then `Text`.
    public static DesignDocument? ReadToEdit(string text, out string? problem)
    {
        var read = Read(text, out problem);
        return read is { tabStrips.Count: > 0 } ? Read(new DesignTextEditor(read).WithPages(read.tabStrips), out problem) : read;
    }

    // Null where the text holds no form, and then `problem` says why.
    public static DesignDocument? Read(string text, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(text);
        problem = null;
        XDocument xml;
        try
        {
            xml = FormXaml.Load(text);
        }
        catch (XmlException)
        {
            problem = FirstError(FormXaml.Read(text).Diagnostics);
            return null;
        }

        var document = new DesignDocument(text);
        var diagnostics = new FormXamlDiagnosticBag();
        var reader = new FormXamlReader(diagnostics,
            read: (element, component) =>
            {
                document.Components.Add(component);
                document.elements[component] = element;
            },
            written: (component, property, at) =>
            {
                if (!document.written.TryGetValue((component, property), out var places))
                    document.written[(component, property)] = places = [];
                places.Add(at);
            });
        var form = reader.Read(xml.Root!);
        if (form is null)
        {
            problem = FirstError(diagnostics.Items);
            return null;
        }

        document.Form = form;
        document.root = xml.Root!;
        // The form or the control stands for its own area. A page does not stand for its own, which has a number.
        document.Components.RemoveAll(component => component.IsOwnArea && component.Container!.Class != ComponentClasses.Page);
        foreach (var panel in document.Components.Where(component => component.IsUnnamed))
            document.panels.Add(document.ElementOf(panel), panel);
        document.version = reader.Version;
        document.tabStrips = reader.TabStrips;
        return document;
    }

    // The text with some edits made, which are in the order of their offsets.
    public string Applied(IReadOnlyList<DesignTextEdit> edits)
    {
        var changed = new StringBuilder(Text);
        foreach (var edit in edits.Reverse())
            changed.Remove(edit.Offset, edit.Length).Insert(edit.Offset, edit.Text);
        return changed.ToString();
    }

    // A value of the form's as this document writes it: version 1 has the ends of a Line in a Frame or a page in twips, where the form has pixels.
    public double InText(ComponentClass componentClass, ComponentInstance? container, double value) =>
        version == 1 && componentClass == ComponentClasses.Line && container is not null && !container.Class.Has(Properties.ScaleMode)
            ? Units.ToTwips(value)
            : value;

    private static string? FirstError(IReadOnlyList<FormXamlDiagnostic> diagnostics) =>
        diagnostics.FirstOrDefault(diagnostic => diagnostic.Severity == FormXamlSeverity.Error)?.Message;

    public XElement ElementOf(ComponentInstance component) => elements[component];

    // Whether the text writes a component: the pages of a TabStrip that wrote no tabs are in the form alone.
    public bool IsWritten(ComponentInstance component) => ((IXmlLineInfo)ElementOf(component)).HasLineInfo();

    // How a designer names a component. A panel without a name has the number of its element's place among the others, also once the element is moved.
    public DesignControl ControlOf(ComponentInstance component) => component.IsUnnamed
        ? DesignControl.OfPanel(root.Descendants().Where(panels.ContainsKey).TakeWhile(element => element != ElementOf(component)).Count())
        : component.Class == ComponentClasses.Page ? PageOf(component.Container!, component.Container!.Contents.TakeWhile(page => page != component).Count())
        : new(component.Name, component.Index);

    // How a designer names a page: by its place in its MultiPage, as its name can be another page's or a control's.
    public static DesignControl PageOf(ComponentInstance multiPage, int page) => DesignControl.OfPage(new(multiPage.Name, multiPage.Index), page);

    // Puts a component's element where an edit puts its text, so that the panels without a name have the numbers of the text after the edit.
    public void Put(ComponentInstance component, XElement element, XElement owner, XElement? after)
    {
        if (element.Parent is not null)
            element.Remove();
        if (after is null)
            owner.AddFirst(element);
        else
            after.AddAfterSelf(element);
        elements[component] = element;
        if (component.IsUnnamed)
            panels[element] = component;
    }

    // Puts the element of a component of another document in this one, with what it holds. Gives the element.
    public XElement Take(DesignDocument from, ComponentInstance component, XElement owner, XElement? after)
    {
        var element = from.ElementOf(component);
        foreach (var (panel, held) in from.panels.Where(each => each.Key.AncestorsAndSelf().Contains(element)))
            (panels[panel], elements[held]) = (held, panel);
        Put(component, element, owner, after);
        return element;
    }

    // The attributes and the property elements that write a property, in the document's order.
    public IReadOnlyList<XObject> Written(ComponentInstance component, PropertyDefinition property) =>
        written.TryGetValue((component, property), out var places) ? places : [];

    // The component of a name, or the page of the MultiPage that has the name. Several pages can have one name, so a page is found by its own only where
    // nothing else has it.
    private ComponentInstance? Named(DesignControl control)
    {
        var named = Form.Find(control.Name, control.Index);
        if (control.Page is { } page)
            return named?.Class == ComponentClasses.MultiPage ? named.Contents.ElementAtOrDefault(page) : null;
        return named?.Class == ComponentClasses.Page
            && Form.Components.Count(component => string.Equals(component.Name, control.Name, StringComparison.OrdinalIgnoreCase)) > 1 ? null : named;
    }

    // The components of some controls, the form's root for no control. False where one is not in the form, which `missing` then names.
    public bool TryFind(IReadOnlyList<DesignControl> controls, out IReadOnlyList<ComponentInstance> found,
        [NotNullWhen(false)] out DesignControl? missing)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var components = new List<ComponentInstance>();
        found = components;
        missing = null;
        foreach (var control in controls)
        {
            var component = control.Panel is { } number
                ? root.Descendants().Where(panels.ContainsKey).Skip(number).Take(number < 0 ? 0 : 1).Select(element => panels[element]).FirstOrDefault()
                : Named(control);
            if (component is null)
            {
                missing = control;
                return false;
            }

            if (!components.Contains(component))
                components.Add(component);
        }

        if (controls.Count == 0)
            components.Add(Form.Root);
        return true;
    }
}
