using System.Diagnostics.CodeAnalysis;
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

    private int version;

    private DesignDocument(string text)
    {
        Text = text;
        Lines = FormXamlText.LineStarts(text);
    }

    public string Text { get; }

    public int[] Lines { get; }

    public FormDefinition Form { get; private set; } = null!;

    // The components in the document's order, the form's root first.
    public List<ComponentInstance> Components { get; } = [];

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
            named: (attribute, component) =>
            {
                document.Components.Add(component);
                document.elements[component] = attribute.Parent!;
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
        document.version = reader.Version;
        return document;
    }

    // A value of the form's as this document writes it: version 1 has the ends of a Line in a Frame or a page in twips, where the form has pixels.
    public double InText(ComponentClass componentClass, ComponentInstance? container, double value) =>
        version == 1 && componentClass == ComponentClasses.Line && container is not null && !container.Class.Has(Properties.ScaleMode)
            ? Units.ToTwips(value)
            : value;

    private static string? FirstError(IReadOnlyList<FormXamlDiagnostic> diagnostics) =>
        diagnostics.FirstOrDefault(diagnostic => diagnostic.Severity == FormXamlSeverity.Error)?.Message;

    public XElement ElementOf(ComponentInstance component) => elements[component];

    // The attributes and the property elements that write a property, in the document's order.
    public IReadOnlyList<XObject> Written(ComponentInstance component, PropertyDefinition property) =>
        written.TryGetValue((component, property), out var places) ? places : [];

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
            if (Form.Find(control.Name, control.Index) is not { } component)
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
