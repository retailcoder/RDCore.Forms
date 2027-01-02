// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using System.Text;
using System.Text.RegularExpressions;
using RDCore.Forms.Libraries;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.SDK.Workspace;

namespace RDCore.Forms.Import.VB6;

/// <summary>
/// Reads a VB6 designer file (<c>.frm</c>, <c>.ctl</c> or <c>.pag</c>) and its companion binary file into a <see cref="FormDefinition"/>.
/// </summary>
/// <remarks>
/// <para>
/// The designer half, from <c>VERSION</c> to the root block's <c>End</c>, becomes the form; the rest of the file is returned as
/// <see cref="VB6FormImport.ModuleText"/>. Property and class names are read without regard to case. A component's
/// <c>Index</c> becomes its <see cref="ComponentInstance.Index"/>, and a root's <c>Client*</c> rectangle its position and size.
/// A file's positions and sizes are twips whatever a container's <c>ScaleMode</c>, and are read as pixels, at 15 twips a pixel. A Line's
/// ends are in its container's scale, and are read as written.
/// </para>
/// <para>
/// A read does not throw on what a file holds. A property the model does not have, or whose value it cannot hold, is kept as an
/// <see cref="UnmodelledProperty"/>, and so is a property bag other than a Font its class has; a component of a class the model does
/// not have as a control or a menu, such as an ActiveX control, or with no name, or nested deeper than <see cref="MaxNestingDepth"/>,
/// is kept as an <see cref="UnmodelledComponent"/>; a header line that names no control library is kept in
/// <see cref="VB6FormImport.UnmodelledHeader"/>, and a root block that is not a form's in <see cref="VB6FormImport.UnmodelledRoot"/>.
/// Each of these is reported in <see cref="VB6FormImport.Diagnostics"/>. A property or a property bag the model does not have is
/// reported when VB6 declares it as a property of the component's class (<see cref="VB6ImportDiagnosticKind.UnmodelledProperty"/>),
/// but for the root's <c>LinkTopic</c>; what only the designer writes is not reported.
/// A line that cannot be read and an <c>EndProperty</c> that closes nothing are reported and left out. The <c>VERSION</c> line is
/// left out, and so are the header lines of a file that holds no form. A property a block sets twice has the value of its last line.
/// </para>
/// <para>
/// A control that writes no <c>Font</c>, on a <c>VB.Form</c> that writes one, takes a copy of that form's font. A component placed
/// inside one that cannot hold it, such as a control inside a ListBox, is placed in the nearest enclosing component that can, at its
/// position as written. A companion record is read in the shape its property's type has: a string cited as
/// <c>$"Form1.frx":0000</c> has a 4-byte length, and one cited as <c>"Form1.frx":0000</c> a 1-byte length and ends at its first NUL;
/// a picture is a 4-byte length of the rest, the signature <c>lt\0\0</c>, then the image file's 4-byte length and its bytes, an image
/// of no bytes being no picture; a List is a 2-byte count, then, for a list that is not empty, a 2-byte word, then each item's 2-byte
/// length and bytes; an ItemData is a List of the decimal text of each Long.
/// </para>
/// </remarks>
public static partial class VB6FormReader
{
    /// <summary>
    /// How deep the blocks of a designer file are read, the root's included: 2,500. A block nested deeper is kept as text, its own
    /// contents included.
    /// </summary>
    public const int MaxNestingDepth = 2_500;

    /// <summary>
    /// Reads a designer file's text and its companion binary file.
    /// </summary>
    /// <param name="designerFile">The designer file's text.</param>
    /// <param name="companion">
    /// The companion binary file's bytes, read for every property that cites a companion record, or <see langword="null"/> when there
    /// is none. A property citing one is then kept as text.
    /// </param>
    /// <param name="options">
    /// How strings in the companion are decoded, and the project's own classes; <see langword="null"/> for
    /// <see cref="VB6ImportOptions.Default"/>.
    /// </param>
    /// <returns>The form, the module text, and what the import reports.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="designerFile"/> is <see langword="null"/>.</exception>
    public static VB6FormImport Read(string designerFile, byte[]? companion = null, VB6ImportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(designerFile);
        options ??= VB6ImportOptions.Default;

        var read = companion is null ? null : new Companion(companion, options.Encoding);
        return Read(designerFile, options, cited => (read, cited));
    }

    /// <summary>
    /// Reads a designer file, and the companion binary files its properties cite, such as <c>Form1.frx</c>: each one by the name the
    /// designer file cites, from the designer file's folder, its name compared without regard to case. A cited name that is a rooted
    /// path, such as a network path, is not read, and neither is one that holds a NUL: the property is reported as citing a missing
    /// companion.
    /// </summary>
    /// <param name="path">The designer file's path.</param>
    /// <param name="options">
    /// How the designer file and the strings in its companions are decoded, and the project's own classes; <see langword="null"/> for
    /// <see cref="VB6ImportOptions.Default"/>.
    /// </param>
    /// <returns>The form, the module text, and what the import reports.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty, or holds a NUL.</exception>
    /// <exception cref="IOException">The designer file, or a companion file that was found, cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">
    /// The designer file, or a companion file that was found, or the designer file's folder, cannot be accessed.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="ModuleFileText.Decode"/> refuses the code page of the encoding.</exception>
    public static VB6FormImport ReadFile(string path, VB6ImportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        options ??= VB6ImportOptions.Default;

        var fullPath = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(fullPath) ?? "";
        var text = TextOf(File.ReadAllBytes(fullPath), options.Encoding);
        var companions = new Dictionary<string, (Companion?, string)>(StringComparer.OrdinalIgnoreCase);
        return Read(text, options, cited =>
        {
            if (!companions.TryGetValue(cited, out var found))
            {
                var (lookedFor, file) = FindCompanion(folder, cited);
                found = (file is null ? null : new Companion(File.ReadAllBytes(file), options.Encoding), lookedFor);
                companions[cited] = found;
            }

            return found;
        });
    }

    private static VB6FormImport Read(string designerFile, VB6ImportOptions options,
        Func<string, (Companion? Companion, string LookedFor)> companions)
    {
        var diagnostics = new DiagnosticBag();
        var file = DesignerFile.Parse(designerFile, diagnostics);
        var importer = new Importer(diagnostics, companions, options);
        var form = file.Root is null ? null : importer.Import(file, file.Root);
        return new VB6FormImport(form, importer.UnmodelledRoot, importer.UnmodelledHeader, file.ModuleText, file.ModuleLine, diagnostics.Items);
    }

    // A designer file's text, read as the platform reads a module file: its byte order mark, else UTF-8 when its bytes are valid UTF-8,
    // else the code page.
    internal static string TextOf(byte[] bytes, Encoding ansi) => ModuleFileText.Decode(bytes, ansi.CodePage).Text;

    // The path a cited companion is looked for at, and the file found there. A rooted name, a network path among them, is not in the
    // designer file's folder, and a name with a NUL is no file's: neither is looked for.
    internal static (string LookedFor, string? File) FindCompanion(string folder, string cited)
    {
        if (cited.Contains('\0') || Path.IsPathRooted(cited))
        {
            return (cited, null);
        }

        var path = Path.GetFullPath(Path.Combine(folder, cited));
        return (path, FindIgnoringCase(path));
    }

    // The file at the path, or else the one of its folder whose name differs from it only in case.
    private static string? FindIgnoringCase(string path)
    {
        if (File.Exists(path))
        {
            return path;
        }

        var folder = Path.GetDirectoryName(path);
        var name = Path.GetFileName(path);
        return folder is not null && Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    [GeneratedRegex("""^"\{(?<id>[0-9A-Fa-f-]{36})\}#(?<version>[^#"]*)#[^"]*"\s*;\s*"(?<file>[^"]*)"$""")]
    private static partial Regex LibraryReference();

    // A Font bag's fields, in any case and any order; a field the bag leaves out keeps the default font's.
    internal static FormFont? ReadFont(DesignerBag bag)
    {
        var font = FormFont.Default;
        foreach (var field in bag.Properties)
        {
            var value = ValueLiteral.Parse(field.Value);
            switch (field.Name.ToLowerInvariant(), value)
            {
                case ("name", ValueLiteral.Text text):
                    font = font with { Name = text.Value };
                    break;
                case ("size", ValueLiteral.Number { Value: > 0 and <= float.MaxValue } size):
                    font = font with { Size = size.Value };
                    break;
                case ("charset", ValueLiteral.Number { IsIntegral: true, Value: >= 0 and <= 255 } charset):
                    font = font with { Charset = (int)charset.Value };
                    break;
                case ("weight", ValueLiteral.Number { IsIntegral: true, Value: >= 0 and <= 1000 } weight):
                    font = font with { Weight = (int)weight.Value };
                    break;
                case ("underline", ValueLiteral.Number underline):
                    font = font with { Underline = underline.Value != 0 };
                    break;
                case ("italic", ValueLiteral.Number italic):
                    font = font with { Italic = italic.Value != 0 };
                    break;
                case ("strikethrough", ValueLiteral.Number strikethrough):
                    font = font with { Strikethrough = strikethrough.Value != 0 };
                    break;
                default:
                    return null;
            }
        }

        return font;
    }

    private sealed class Importer(DiagnosticBag diagnostics, Func<string, (Companion? Companion, string LookedFor)> companions,
        VB6ImportOptions options)
    {
        private static readonly Dictionary<string, PropertyDefinition> ClientRectangle = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ClientLeft"] = Properties.Left,
            ["ClientTop"] = Properties.Top,
            ["ClientWidth"] = Properties.Width,
            ["ClientHeight"] = Properties.Height,
        };

        public UnmodelledComponent? UnmodelledRoot { get; private set; }

        public List<UnmodelledProperty> UnmodelledHeader { get; } = [];

        // The RDForms class a class of VB6's port map ports to: VB.TextBox is RDForms.TextBox. A name VB's library does not have, such as
        // VB.MultiPage, has none: RDForms has a MultiPage, which MSForms' ports to. MSComctlLib's ImageList is read, and the map does not have
        // it. VB's two scroll bars are one class of RDForms, each with an orientation. A ProgressBar is horizontal unless its file says
        // otherwise, whatever its shape. A file names a class with its library: a name without one has none, though the map would find it.
        private static ComponentClass? PortedClass(string typeName, out ControlOrientation? orientation)
        {
            orientation = null;
            if (typeName.Equals("MSComctlLib.ImageList", StringComparison.OrdinalIgnoreCase))
            {
                return ComponentClasses.ImageList;
            }

            if (!typeName.Contains('.') || FormsPortMap.VB6.TypeOf(typeName) is not { Kind: TypePortKind.Class } port)
            {
                return null;
            }

            var ported = ComponentClasses.ByTypeName(port.RDFormsName);
            orientation = ReferenceEquals(ported, ComponentClasses.ProgressBar) ? ControlOrientation.Horizontal : port.Orientation;
            return ported;
        }

        public FormDefinition? Import(DesignerFile file, DesignerBlock root)
        {
            if (root.Name.Length == 0)
            {
                diagnostics.Add(VB6ImportDiagnosticKind.NamelessComponent, VB6ImportSeverity.Error, root.Line, root.TypeName);
                UnmodelledRoot = new UnmodelledComponent(root.TypeName, root.Name, 0, root.Text);
                return null;
            }

            var rootClass = PortedClass(root.TypeName, out _);
            if (rootClass is not { Kind: ComponentKind.Root })
            {
                diagnostics.Add(VB6ImportDiagnosticKind.NotAFormRoot, root.Line, root.TypeName);
                UnmodelledRoot = new UnmodelledComponent(root.TypeName, root.Name, 0, root.Text);
                return null;
            }

            var (index, invalidIndex) = ReadIndex(root);
            var rootInstance = new ComponentInstance(rootClass, root.Name, index) { Format = FormFormat.VB6, Ansi = options.Encoding };
            foreach (var property in root.Properties)
            {
                if (ClientRectangle.TryGetValue(property.Name, out var axis))
                {
                    SetFromText(rootInstance, axis, property, root.Name);
                }
                else if (Modelled(rootClass, root.TypeName, property.Name) is var (definition, values)
                    && definition != Properties.Left && definition != Properties.Top
                    && definition != Properties.Width && definition != Properties.Height)
                {
                    SetFromText(rootInstance, definition, property, root.Name, values);
                }
                else if (!property.Name.Equals("Index", StringComparison.OrdinalIgnoreCase) || property == invalidIndex)
                {
                    // the window's outer rectangle among them: the model holds the client rectangle.
                    KeepProperty(rootInstance, root.TypeName, property);
                }
            }

            StateScaleMode(rootInstance);
            ReadBags(rootInstance, root);
            var form = new FormDefinition(rootInstance);
            ReadHeader(file, form);

            var ambientFont = rootClass == ComponentClasses.Form && rootInstance.IsSet(Properties.Font) ? rootInstance.Get(Properties.Font) : (FormFont?)null;
            ReadContents(rootInstance, root, ambientFont);
            return form;
        }

        // VB6 leaves a ScaleMode of twips, its default, out of the file. RDForms' default is pixels, so the component states it, and a port keeps it.
        private static void StateScaleMode(ComponentInstance instance)
        {
            if (instance.Class.Has(Properties.ScaleMode) && !instance.IsSet(Properties.ScaleMode))
            {
                instance.Set(Properties.ScaleMode, ScaleMode.Twip);
            }
        }

        // Depth first in the file's order, with a stack of its own rather than the call stack, so a deep file costs no recursion.
        private void ReadContents(ComponentInstance root, DesignerBlock rootBlock, FormFont? ambientFont)
        {
            var pending = new Stack<(ComponentInstance Container, DesignerBlock Block, int Depth)>();
            Push(pending, root, rootBlock, 1);
            while (pending.TryPop(out var next))
            {
                var (container, child, depth) = next;
                if (depth > MaxNestingDepth)
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.NestingTooDeep, child.Line, child.Name, MaxNestingDepth);
                    KeepAsText(container, child);
                    continue;
                }

                if (child.Name.Length == 0)
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.NamelessComponent, child.Line, child.TypeName);
                    KeepAsText(container, child);
                    continue;
                }

                var componentClass = PortedClass(child.TypeName, out var orientation)
                    ?? options.Classes.FirstOrDefault(c => c.TypeName.Equals(child.TypeName, StringComparison.OrdinalIgnoreCase));
                if (componentClass is null or { Kind: ComponentKind.Root })
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.UnmodelledClass, child.Line, child.TypeName, child.Name);
                    KeepAsText(container, child);
                    continue;
                }

                var (index, invalidIndex) = ReadIndex(child);
                var instance = new ComponentInstance(componentClass, child.Name, index);
                if (orientation is { } way)
                {
                    instance.Set(Properties.Orientation, way);
                }

                Place(instance, container, child.Line);

                var items = componentClass.Has(Properties.Items) ? new ItemRecords() : null;
                foreach (var property in child.Properties)
                {
                    if (items is not null && ReadItems(instance, property, items))
                    {
                        continue;
                    }

                    // a property only a running program sets is not the form's: one in the file is kept as it is.
                    // a VB6 member RDForms names or values differently reads through the port map: a ListBox's Style as CheckBoxes, a
                    // CheckBox's 2 as Null.
                    if (Modelled(componentClass, child.TypeName, property.Name) is var (definition, values) && definition is { RunTimeOnly: false })
                    {
                        SetFromText(instance, definition, property, instance.ToString(), values);
                    }
                    else if (!property.Name.Equals("Index", StringComparison.OrdinalIgnoreCase) || property == invalidIndex)
                    {
                        KeepProperty(instance, child.TypeName, property);
                    }
                }

                StateScaleMode(instance);
                if (items?.Texts is { } texts)
                {
                    // Data past the last item is no item's.
                    instance.Set(Properties.Items, ListItem.WithItemData([.. texts.Select(text => new ListItem(text))], items.Data ?? []));
                }

                // a control whose Font bag could not be read keeps that bag as text, and does not take the form's font as well.
                var hasFontBag = ReadBags(instance, child);
                if (ambientFont is { } font && componentClass.Has(Properties.Font) && !hasFontBag)
                {
                    instance.Set(Properties.Font, font);
                }

                OffsetByTimers(instance, container);
                Push(pending, instance, child, depth);
            }
        }

        // What a ListBox's or a ComboBox's List and ItemData cite, which the file holds in either order: its items' texts and their data.
        private sealed class ItemRecords
        {
            public IReadOnlyList<string>? Texts { get; set; }

            public IReadOnlyList<int>? Data { get; set; }
        }

        // Reads a List or an ItemData into the records, or keeps it as text where it cannot be read; false for any other property.
        private bool ReadItems(ComponentInstance instance, DesignerProperty property, ItemRecords items)
        {
            if (property.Name.Equals("List", StringComparison.OrdinalIgnoreCase))
            {
                items.Texts = ReadRecord<IReadOnlyList<string>>(instance, property) ?? items.Texts;
                return true;
            }

            if (property.Name.Equals("ItemData", StringComparison.OrdinalIgnoreCase))
            {
                items.Data = ReadRecord<IReadOnlyList<int>>(instance, property) ?? items.Data;
                return true;
            }

            return false;
        }

        // The companion's record a property cites, or null where it cites none that can be read, after a diagnostic, and the property is kept as text.
        private T? ReadRecord<T>(ComponentInstance instance, DesignerProperty property)
            where T : class
        {
            var component = instance.ToString();
            if (ValueLiteral.Parse(property.Value) is ValueLiteral.Citation citation)
            {
                return TryReadCited(instance, typeof(T), property, component, citation, out var record) ? (T?)record : null;
            }

            KeepInvalid(instance, property, component);
            return null;
        }

        // A property line the model does not have, kept as text, and reported with its value.
        private void KeepProperty(ComponentInstance instance, string typeName, DesignerProperty property)
        {
            if (Keep(instance, typeName, property.Name, property.Value))
            {
                diagnostics.Add(VB6ImportDiagnosticKind.UnmodelledProperty, property.Line, property.Name, instance.ToString(),
                    property.ValueWithoutComment);
            }
        }

        // A property bag the model does not have, or cannot read, kept as text. Its text is several lines, so its report has no value.
        private void KeepProperty(ComponentInstance instance, string typeName, DesignerBag bag)
        {
            if (Keep(instance, typeName, bag.Name, bag.Text))
            {
                diagnostics.AddMessage(VB6ImportDiagnosticKind.UnmodelledProperty, "UnmodelledPropertyBag", bag.Line, bag.Name,
                    instance.ToString());
            }
        }

        // Keeps the property as text. True where that is to be reported: the first time for the component, when VB6 declares it as a
        // property of the class and the model does not have it. So what only the designer writes, such as _ExtentX, is not reported, nor is
        // a root's LinkTopic, which VB6 writes in every form, nor a bag or an Index already reported as invalid: the model has Font, VB6
        // declares no Images, and Index is named here.
        private static bool Keep(ComponentInstance instance, string typeName, string name, string text)
        {
            var first = !instance.UnmodelledProperties.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            instance.UnmodelledProperties.Add(new UnmodelledProperty(name, text));
            var dot = typeName.IndexOf('.');
            return first && dot > 0
                && !name.Equals("Index", StringComparison.OrdinalIgnoreCase)
                && !(instance.Container is null && name.Equals("LinkTopic", StringComparison.OrdinalIgnoreCase))
                && Modelled(instance.Class, typeName, name) is null
                && RDFormsLibraries.DeclaresProperty(typeName[..dot], typeName[(dot + 1)..], name);
        }

        // The model's property a VB6 property is, for a root and for a child: the one the port map renames it to, where a VB6 form has it, or else
        // one of its own name, with the values the port converts; null where the model has none. A CheckBox's Alignment is its CheckAlign, though the model has an Alignment.
        private static (PropertyDefinition Definition, ValuePort? Values)? Modelled(ComponentClass componentClass, string typeName, string propertyName)
        {
            var port = FormsPortMap.VB6.MemberOf(typeName, propertyName);
            var ported = port is null ? null : componentClass.Property(port.RDFormsName);
            // Align is Dock only once the form is ported.
            var definition = ported is not null && FormLayout.Has(FormFormat.VB6, ported) ? ported : componentClass.Property(propertyName);
            // VB6's Columns of a ListBox is a number, how many columns its items flow into: not RDForms' Columns.
            // Nor is a UserControl's own Margin or Dock the one that places a control of RDForms.
            if (definition is null || ReferenceEquals(definition, Properties.Columns) || !FormLayout.Has(FormFormat.VB6, definition))
                return null;

            var values = port?.Value is { } converted && definition.Name.Equals(port.RDFormsName, StringComparison.OrdinalIgnoreCase) ? converted : null;
            return (definition, values);
        }

        // A block's children, one level deeper than the block, pushed last first so the first is read first.
        private static void Push(Stack<(ComponentInstance, DesignerBlock, int)> pending, ComponentInstance container, DesignerBlock block, int depth)
        {
            for (var at = block.Children.Count - 1; at >= 0; at--)
            {
                pending.Push((container, block.Children[at], depth + 1));
            }
        }

        // VB6 places a control written inside a Timer, which holds no control, at the Timer's Left and Top added to its own. A control
        // written inside another control that cannot hold it keeps the position the file gives it.
        private static void OffsetByTimers(ComponentInstance instance, ComponentInstance writtenIn)
        {
            if (!instance.Class.Has(Properties.Left))
            {
                return;
            }

            for (ComponentInstance? host = writtenIn; host is not null && host != instance.Container; host = host.Container)
            {
                if (ReferenceEquals(host.Class, ComponentClasses.Timer))
                {
                    instance.Set(Properties.Left, instance.Get(Properties.Left) + host.Get(Properties.Left))
                        .Set(Properties.Top, instance.Get(Properties.Top) + host.Get(Properties.Top));
                }
            }
        }

        // In the component the file places it in, or else in the nearest enclosing component that can hold it; the root holds any
        // control and any menu.
        private void Place(ComponentInstance instance, ComponentInstance writtenIn, int line)
        {
            for (ComponentInstance? container = writtenIn; container is not null; container = container.Container)
            {
                if (CanHold(container, instance.Class))
                {
                    if (container != writtenIn)
                    {
                        diagnostics.Add(VB6ImportDiagnosticKind.MisplacedComponent, line, writtenIn.ToString(), instance.ToString(), container.ToString());
                    }

                    instance.SetContainer(container);
                    return;
                }
            }
        }

        private static bool CanHold(ComponentInstance container, ComponentClass content) => content.Kind switch
        {
            ComponentKind.Menu => container.Class.Kind is ComponentKind.Root or ComponentKind.Menu,
            _ => container.Class.IsContainer,
        };

        private static void KeepAsText(ComponentInstance container, DesignerBlock block) =>
            container.UnmodelledContents.Add(new UnmodelledComponent(block.TypeName, block.Name, container.Contents.Count, block.Text));

        // The block's Index, and the Index line kept as text when its value is not one.
        private (int? Index, DesignerProperty? Invalid) ReadIndex(DesignerBlock block)
        {
            var index = block.Properties.LastOrDefault(p => p.Name.Equals("Index", StringComparison.OrdinalIgnoreCase));
            if (index is null)
            {
                return (null, null);
            }

            if (ValueLiteral.Parse(index.Value) is ValueLiteral.Number { IsIntegral: true, Value: >= 0 and <= short.MaxValue } number)
            {
                return ((int)number.Value, null);
            }

            diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, index.Line, index.Name, block.Name);
            return (null, index);
        }

        private void ReadHeader(DesignerFile file, FormDefinition form)
        {
            foreach (var line in file.Header)
            {
                if (!line.Name.Equals("Object", StringComparison.OrdinalIgnoreCase))
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.UnmodelledHeaderLine, line.Line, line.Name);
                    UnmodelledHeader.Add(new UnmodelledProperty(line.Name, line.Value));
                    continue;
                }

                var match = LibraryReference().Match(line.Value);
                if (match.Success && Guid.TryParse(match.Groups["id"].Value, out var id))
                {
                    form.ControlLibraries.Add(new ControlLibraryReference(id, match.Groups["version"].Value, match.Groups["file"].Value));
                }
                else
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.UnreadLibraryReference, line.Line, line.Value);
                    UnmodelledHeader.Add(new UnmodelledProperty(line.Name, line.Value));
                }
            }
        }

        // Whether the block has a Font bag the instance's class could take, read or kept as text.
        private bool ReadBags(ComponentInstance instance, DesignerBlock block)
        {
            var hasFontBag = false;
            foreach (var bag in block.Bags)
            {
                var isFont = bag.Name.Equals("Font", StringComparison.OrdinalIgnoreCase) && instance.Class.Has(Properties.Font);
                hasFontBag |= isFont;
                if (isFont && ReadFont(bag) is { } font)
                {
                    instance.Set(Properties.Font, font);
                    continue;
                }

                if (isFont)
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, bag.Line, bag.Name, instance.ToString());
                }

                if (bag.Name.Equals("Images", StringComparison.OrdinalIgnoreCase) && instance.Class.Has(Properties.ListImages)
                    && ReadImages(bag, instance) is { } images)
                {
                    instance.Set(Properties.ListImages, images);
                    continue;
                }

                KeepProperty(instance, block.TypeName, bag);
            }

            return hasFontBag;
        }

        // An ImageList's Images: NumListImages, then a ListImage1, ListImage2... bag for each, with its Picture, Key and Object.Tag.
        // Null, after a diagnostic, where any part of it cannot be read, and the whole bag is kept as text. A Key another picture has, without
        // regard to case, is reported and kept as text, and the picture has no name.
        private IReadOnlyList<ListImage>? ReadImages(DesignerBag bag, ComponentInstance instance)
        {
            var component = instance.ToString();
            var count = bag.Properties.Count == 1 ? bag.Properties[0] : null;
            if (count is null || !count.Name.Equals("NumListImages", StringComparison.OrdinalIgnoreCase)
                || ValueLiteral.Parse(count.Value) is not ValueLiteral.Number { IsIntegral: true } number || number.Value != bag.Bags.Count)
            {
                diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, count?.Line ?? bag.Line, $"{bag.Name}.NumListImages", component);
                return null;
            }

            var images = new List<ListImage>(bag.Bags.Count);
            foreach (var item in bag.Bags)
            {
                var name = $"ListImage{images.Count + 1}";
                if (!item.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || item.Bags.Count > 0)
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, item.Line, $"{bag.Name}.{item.Name}", component);
                    return null;
                }

                if (ReadImage(item, $"{bag.Name}.{name}", component) is not { } image)
                {
                    return null;
                }

                if (image.Name.Length > 0 && images.Any(other => other.Name.Equals(image.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, item.Line, $"{bag.Name}.{name}.Key", component);
                    instance.UnmodelledProperties.Add(new UnmodelledProperty($"{bag.Name}.{name}.Key", image.Name));
                    image = image with { Name = "" };
                }

                images.Add(image);
            }

            return images;
        }

        // One ListImage: its Picture, cited in the companion, and its Key and Object.Tag, each written once at most.
        private ListImage? ReadImage(DesignerBag item, string path, string component)
        {
            byte[]? picture = null;
            string key = "", tag = "";
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in item.Properties)
            {
                var at = $"{path}.{field.Name}";
                var read = seen.Add(field.Name)
                    ? field.Name.ToLowerInvariant() switch
                    {
                        "picture" => ReadObjectPicture(field, at, component, out picture),
                        "key" => ReadText(field, at, component, out key),
                        "object.tag" => ReadText(field, at, component, out tag),
                        _ => Invalid(field, at, component),
                    }
                    : Invalid(field, at, component);
                if (!read)
                {
                    return null;
                }
            }

            if (picture is null)
            {
                diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, item.Line, $"{path}.Picture", component);
                return null;
            }

            return new ListImage(picture) { Name = key, Tag = tag };
        }

        private bool ReadObjectPicture(DesignerProperty field, string path, string component, out byte[]? picture)
        {
            picture = null;
            if (ValueLiteral.Parse(field.Value) is not ValueLiteral.Citation { IsDollar: false } citation)
            {
                return Invalid(field, path, component);
            }

            var (companion, lookedFor) = companions(citation.FileName);
            if (companion is null)
            {
                diagnostics.Add(VB6ImportDiagnosticKind.MissingCompanion, field.Line, path, component, lookedFor);
                return false;
            }

            if (!companion.TryReadObjectPicture(citation.Offset, out var image))
            {
                diagnostics.Add(VB6ImportDiagnosticKind.MissingRecord, field.Line, path, component,
                    citation.Offset.ToString("X4", System.Globalization.CultureInfo.InvariantCulture), citation.FileName);
                return false;
            }

            picture = image;
            return true;
        }

        // A text written in quotes, or cited in the companion.
        private bool ReadText(DesignerProperty field, string path, string component, out string text)
        {
            text = "";
            switch (ValueLiteral.Parse(field.Value))
            {
                case ValueLiteral.Text written:
                    text = written.Value;
                    return true;
                case ValueLiteral.Citation citation:
                    var (companion, lookedFor) = companions(citation.FileName);
                    if (companion is null)
                    {
                        diagnostics.Add(VB6ImportDiagnosticKind.MissingCompanion, field.Line, path, component, lookedFor);
                        return false;
                    }

                    if (TryReadRecord(companion, typeof(string), citation, out var record) && record is string cited)
                    {
                        text = cited;
                        return true;
                    }

                    diagnostics.Add(VB6ImportDiagnosticKind.MissingRecord, field.Line, path, component,
                        citation.Offset.ToString("X4", System.Globalization.CultureInfo.InvariantCulture), citation.FileName);
                    return false;
                default:
                    return Invalid(field, path, component);
            }
        }

        private bool Invalid(DesignerProperty field, string path, string component)
        {
            diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, field.Line, path, component);
            return false;
        }

        private void SetFromText(ComponentInstance instance, PropertyDefinition definition, DesignerProperty property, string component,
            ValuePort? values = null)
        {
            var literal = ValueLiteral.Parse(property.Value);
            if (literal is ValueLiteral.Citation citation)
            {
                SetFromCompanion(instance, definition, property, component, citation);
                return;
            }

            if (values is not null && literal is ValueLiteral.Number legacy)
            {
                // a value the port maps, such as a CheckBox's 2: Null, or a ListBox's Style 1: CheckBoxes True.
                if (values.Convert(legacy.Value) is { IsConvertible: true } converted
                    && instance.TryRead(definition, converted.Value is DBNull ? null
                        : converted.Value is int number && definition.ValueType.IsEnum ? Enum.ToObject(definition.ValueType, number) : converted.Value))
                {
                    return;
                }

                KeepInvalid(instance, property, component);
                return;
            }

            if (TryConvert(definition.ValueType, literal, out var value)
                && instance.TryRead(definition, CodeUnits.IsExtent(definition) && value is double twips ? Units.FromTwips(twips) : value))
            {
                // Of two default or cancel buttons, VB6 keeps the one that is later in the file.
                DialogButtons.TakeFromTheOthers(instance, definition, value);
                return;
            }

            KeepInvalid(instance, property, component);
        }

        private void SetFromCompanion(ComponentInstance instance, PropertyDefinition definition, DesignerProperty property, string component,
            ValueLiteral.Citation citation)
        {
            if (TryReadCited(instance, definition.ValueType, property, component, citation, out var record) && !instance.TryRead(definition, record))
            {
                KeepInvalid(instance, property, component);
            }
        }

        // The companion's record of the type that a property cites; false where there is none, after a diagnostic, and the property is kept as text.
        private bool TryReadCited(ComponentInstance instance, Type type, DesignerProperty property, string component, ValueLiteral.Citation citation,
            out object? record)
        {
            record = null;
            if (!HasRecordShape(type, citation))
            {
                KeepInvalid(instance, property, component);
                return false;
            }

            var (companion, lookedFor) = companions(citation.FileName);
            if (companion is null)
            {
                diagnostics.Add(VB6ImportDiagnosticKind.MissingCompanion, property.Line, property.Name, component, lookedFor);
                instance.UnmodelledProperties.Add(new UnmodelledProperty(property.Name, property.Value));
                return false;
            }

            if (!TryReadRecord(companion, type, citation, out record))
            {
                diagnostics.Add(VB6ImportDiagnosticKind.MissingRecord, property.Line, property.Name, component,
                    citation.Offset.ToString("X4", System.Globalization.CultureInfo.InvariantCulture), citation.FileName);
                instance.UnmodelledProperties.Add(new UnmodelledProperty(property.Name, property.Value));
                return false;
            }

            return true;
        }

        private void KeepInvalid(ComponentInstance instance, DesignerProperty property, string component)
        {
            diagnostics.Add(VB6ImportDiagnosticKind.InvalidValue, property.Line, property.Name, component);
            instance.UnmodelledProperties.Add(new UnmodelledProperty(property.Name, property.Value));
        }

        // Whether a property of the type can be cited this way: a string by either citation, a picture or a list by the plain one.
        private static bool HasRecordShape(Type type, ValueLiteral.Citation citation) =>
            type == typeof(string)
            || !citation.IsDollar && (type == typeof(byte[]) || type == typeof(IReadOnlyList<string>) || type == typeof(IReadOnlyList<int>));

        private static bool TryReadRecord(Companion companion, Type type, ValueLiteral.Citation citation, out object? record)
        {
            bool read;
            if (type == typeof(string))
            {
                read = citation.IsDollar
                    ? companion.TryReadLongString(citation.Offset, out var text)
                    : companion.TryReadShortString(citation.Offset, out text);
                record = text;
            }
            else if (type == typeof(byte[]))
            {
                read = companion.TryReadPicture(citation.Offset, out var image);
                record = image;
            }
            else if (type == typeof(IReadOnlyList<string>))
            {
                read = companion.TryReadList(citation.Offset, out var items);
                record = items;
            }
            else
            {
                read = companion.TryReadItemData(citation.Offset, out var values);
                record = values;
            }

            return read;
        }

        // A number in the range of the property's VB type: a short is an Integer, an int a Long, a double a Single.
        private static bool TryConvert(Type type, ValueLiteral literal, out object? value)
        {
            value = null;
            switch (literal)
            {
                case ValueLiteral.Text text when type == typeof(string):
                    value = text.Value;
                    return true;

                case ValueLiteral.Number { Value: >= -float.MaxValue and <= float.MaxValue } number when type == typeof(double):
                    value = number.Value;
                    return true;

                case ValueLiteral.Number { IsIntegral: true, Value: >= short.MinValue and <= short.MaxValue } number when type == typeof(short):
                    value = (short)number.Value;
                    return true;

                case ValueLiteral.Number { IsIntegral: true, Value: >= int.MinValue and <= int.MaxValue } number when type == typeof(int):
                    value = (int)number.Value;
                    return true;

                case ValueLiteral.Number number when type == typeof(bool):
                    value = number.Value != 0;
                    return true;

                case ValueLiteral.Number { IsIntegral: true, Value: >= int.MinValue and <= int.MaxValue } number when type.IsEnum:
                    var member = Enum.ToObject(type, (int)number.Value);
                    value = member;
                    return Enum.IsDefined(type, member);

                case ValueLiteral.Number { IsIntegral: true, Value: >= int.MinValue and <= int.MaxValue } number when type == typeof(FormColor)
                    && FormColor.TryFromOle((int)number.Value, out var color):
                    value = color;
                    return true;

                case ValueLiteral.Word word when type == typeof(MenuShortcut?) && MenuShortcut.TryParse(word.Value.Trim(), out var shortcut):
                    value = shortcut;
                    return true;

                default:
                    return false;
            }
        }
    }
}

/// <summary>
/// How a <see cref="VB6FormReader"/> decodes the text it reads, and the classes it knows beyond VB6's own.
/// </summary>
public sealed class VB6ImportOptions
{
    /// <summary>
    /// The options a read takes when it is given none: the Windows-1252 code page, which VB6 writes on Western European systems.
    /// </summary>
    public static VB6ImportOptions Default { get; } = new();

    /// <summary>
    /// The ANSI code page the strings of a companion file are decoded with, and a designer file read by
    /// <see cref="VB6FormReader.ReadFile"/> that has no byte order mark and is not valid UTF-8: the one of the system that wrote them. It is
    /// also the code page of KeyPress's <c>KeyAscii</c> on the form that is read, until it is ported.
    /// </summary>
    public Encoding Encoding { get; init; } = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    /// <summary>
    /// The classes of the project's own controls, such as the ones <see cref="UserControlClasses.Of"/> makes for its UserControls. A
    /// placed component whose type name, compared without regard to case, is none of <see cref="ComponentClasses"/> is read as an instance of
    /// the first of these with that name; one that is none of these either is kept as text. None by default.
    /// </summary>
    public IReadOnlyList<ComponentClass> Classes { get; init; } = [];
}

/// <summary>
/// What a <see cref="VB6FormReader"/> read from a designer file.
/// </summary>
public sealed class VB6FormImport
{
    internal VB6FormImport(FormDefinition? form, UnmodelledComponent? unmodelledRoot, IReadOnlyList<UnmodelledProperty> unmodelledHeader,
        string moduleText, int moduleLine, IReadOnlyList<VB6ImportDiagnostic> diagnostics)
    {
        Form = form;
        UnmodelledRoot = unmodelledRoot;
        UnmodelledHeader = unmodelledHeader;
        ModuleText = moduleText;
        ModuleLine = moduleLine;
        Diagnostics = diagnostics;
    }

    /// <summary>
    /// The form, or <see langword="null"/> when the file holds none; <see cref="Diagnostics"/> then says why.
    /// </summary>
    public FormDefinition? Form { get; }

    /// <summary>
    /// The file's root block kept as text, when its class is not one of the roots of <see cref="ComponentClasses"/>, or it has no name;
    /// otherwise <see langword="null"/>. <see cref="Form"/> is then <see langword="null"/>.
    /// </summary>
    public UnmodelledComponent? UnmodelledRoot { get; }

    /// <summary>
    /// The <c>Name = Value</c> header lines before the root block that do not name a control library the form's
    /// <see cref="FormDefinition.ControlLibraries"/> lists, kept as they were read. Empty when the file holds no form.
    /// </summary>
    public IReadOnlyList<UnmodelledProperty> UnmodelledHeader { get; }

    /// <summary>
    /// The part of the file after the designer half: its <c>Attribute</c> lines and its code, with the file's own line endings. Empty
    /// when the file has no root block, or its root block has no <c>End</c>.
    /// </summary>
    public string ModuleText { get; }

    /// <summary>
    /// The 1-based line of the file that <see cref="ModuleText"/> starts on.
    /// </summary>
    public int ModuleLine { get; }

    /// <summary>
    /// What the import reports, in the order of the lines it is about; what it reports about one line, in the order it found it.
    /// </summary>
    public IReadOnlyList<VB6ImportDiagnostic> Diagnostics { get; }
}
