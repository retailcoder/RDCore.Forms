using System.Text;
using System.Xml;
using System.Xml.Linq;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.SDK.Workspace.Forms;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Xaml;

/// <summary>
/// Reads and writes RDForms documents: a form as a constrained XAML dialect, with the classes of <see cref="ComponentClasses"/> as its
/// elements.
/// </summary>
/// <remarks>
/// <para>
/// The root element is the form's root component, such as a <c>Form</c>. Its namespace is the document's format: <see cref="Namespace2026_1"/>, or
/// <see cref="Namespace"/> with a <c>FormatVersion</c> attribute for a former document. Each component is an element named for its class, with its <c>Name</c>, its <c>Index</c> in a
/// control array, and each property it sets as an attribute; a component placed in another is a child element of it. A font is a
/// property element, such as <c>Label.Font</c>, and so are a list's items, a root's control libraries, and the properties the model
/// does not have. Only the elements of the format are read: no other XAML element, markup extension or code-behind.
/// </para>
/// <para>
/// In the format 2026.1, a picture is its bytes in base64, or the path of its file where the text has a <c>.</c>, such as <c>assets/app.ico</c>. The path
/// is kept and written back, and the picture is read only through the <see cref="FormPictureOpener"/> that a read is given.
/// </para>
/// <para>
/// A read never throws on what a document holds. It keeps what the model cannot hold as text, as an <see cref="UnmodelledProperty"/>
/// or an <see cref="UnmodelledComponent"/>, and reports it in <see cref="FormXamlRead.Diagnostics"/>. A DTD is refused, nothing
/// outside the document is read, and a document is read up to <see cref="MaxDocumentCharacters"/> characters and
/// <see cref="MaxNestingDepth"/> components deep. A document in a later format, or one that uses something reserved for a later version of RDForms,
/// gives no form.
/// </para>
/// </remarks>
public static class FormXaml
{
    /// <summary>
    /// The XML namespace of a former document's elements: the format before 2026.1.
    /// </summary>
    public const string Namespace = "https://rubberduckvba.ca/schemas/rdforms";

    /// <summary>
    /// The XML namespace of the elements of a document in the format 2026.1, the latest this library reads.
    /// </summary>
    public const string Namespace2026_1 = "https://rubberduckvba.ca/schemas/2026.1/rdforms";

    // The root's word, in the format 2026.1, for a form whose Controls goes from the control on top to the one at the back, and its one value.
    internal const string ControlsOrder = "ControlsOrder";
    internal const string FrontToBack = "FrontToBack";

    // A control's word, in the format 2026.1, for where the form's Controls lists it: a number from 0, over the whole form.
    internal const string ControlsIndex = "ControlsIndex";

    // The latest format, as a person reads it, and the address of a format: its year and number are between the two.
    private const string LatestFormat = "2026.1";
    private const string AddressStart = "https://rubberduckvba.ca/schemas/";
    private const string AddressEnd = "/rdforms";

    // The format of a new form, and of a form that is ported. A form that has a format is written in its own, whatever this is.
    internal static readonly FormFormat NewFormat = FormFormat.V2026_1;

    // The format of a document, by the namespace of its root. Null where it is not a form's; later is then the format, where it is a later one.
    internal static FormFormat? FormatOf(string rootNamespace, out FormDesignerFormatException? later)
    {
        later = null;
        switch (rootNamespace)
        {
            case Namespace:
                return FormFormat.Former;
            case Namespace2026_1:
                return FormFormat.V2026_1;
        }

        if (rootNamespace.Length <= AddressStart.Length + AddressEnd.Length || !rootNamespace.StartsWith(AddressStart, StringComparison.Ordinal)
            || !rootNamespace.EndsWith(AddressEnd, StringComparison.Ordinal))
            return null;
        var format = rootNamespace[AddressStart.Length..^AddressEnd.Length];
        if (format.All(c => c == '.' || char.IsAsciiDigit(c)) && Version.TryParse(format, out var version) && version > Version.Parse(LatestFormat))
            later = FormDesignerFormatException.LaterFormat(format, LatestFormat);
        return null;
    }

    /// <summary>
    /// The version of the former format that this library writes, and the latest it reads: 2. A former document of a later version is read anyway. A
    /// document in the format 2026.1 has none.
    /// </summary>
    /// <remarks>
    /// The versions differ in the unit of a form, a PictureBox or a UserControl that states no <c>ScaleMode</c>, and of the ends of a Line in
    /// a Frame or a page: pixels in version 2, and twips in version 1. A version 1 document is read into a form that states those twips and
    /// has those ends in pixels, and is written as version 2.
    /// </remarks>
    public const int FormatVersion = 2;

    /// <summary>
    /// How deep the components of a document are read, the root's included: 2,500. A component nested deeper is kept as an
    /// <see cref="UnmodelledComponent"/>, its own contents included.
    /// </summary>
    public const int MaxNestingDepth = 2_500;

    /// <summary>
    /// The most characters a document is read to: 67,108,864. A larger document holds no form.
    /// </summary>
    public const int MaxDocumentCharacters = 64 * 1024 * 1024;

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxDocumentCharacters,
        CheckCharacters = false,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
    };

    /// <summary>
    /// Reads a document's text. A picture that is a file's path has the path alone (<see cref="ComponentInstance.PicturePath"/>), and nothing is reported
    /// of it: <see cref="Read(string, FormPictureOpener)"/> reads the pictures too.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <returns>The form, and what the read reports.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
    public static FormXamlRead Read(string document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return ReadNamed(document, named: null);
    }

    /// <summary>
    /// Reads a document's text, with the pictures of the files it names.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="pictures">Gives the picture of each file that the document names by its path. The reader opens none itself.</param>
    /// <returns>
    /// The form, and what the read reports. Where a file gives no picture, the form has none there, and the read says so once for each property that names
    /// it (<see cref="FormXamlDiagnosticKind.PictureNotRead"/>).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> or <paramref name="pictures"/> is <see langword="null"/>.</exception>
    public static FormXamlRead Read(string document, FormPictureOpener pictures)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(pictures);
        using var reader = XmlReader.Create(new StringReader(document), ReaderSettings);
        return ReadDocument(reader, pictures: pictures);
    }

    // The same, with what FormXamlReader calls with the Name attribute of each component.
    internal static FormXamlRead ReadNamed(string document, Action<XAttribute, ComponentInstance>? named)
    {
        using var reader = XmlReader.Create(new StringReader(document), ReaderSettings);
        return ReadDocument(reader, named);
    }

    /// <summary>
    /// Reads a document from a file, its encoding as its XML declaration states, UTF-8 where it states none.
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <returns>The form, and what the read reports.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty, or holds a NUL.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be accessed.</exception>
    public static FormXamlRead ReadFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        using var stream = File.OpenRead(path);
        using var reader = XmlReader.Create(stream, ReaderSettings);
        return ReadDocument(reader);
    }

    // A text's XML, each element and attribute with its line and column.
    internal static XDocument Load(string document)
    {
        using var reader = XmlReader.Create(new StringReader(document), ReaderSettings);
        return XDocument.Load(reader, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
    }

    private static FormXamlRead ReadDocument(XmlReader reader, Action<XAttribute, ComponentInstance>? named = null, FormPictureOpener? pictures = null)
    {
        var diagnostics = new FormXamlDiagnosticBag();
        XDocument document;
        try
        {
            document = XDocument.Load(reader, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
        }
        catch (XmlException e)
        {
            diagnostics.Add(FormXamlDiagnosticKind.MalformedDocument, e.LineNumber, e.Message);
            return new FormXamlRead(null, 0, diagnostics.Items);
        }

        var read = new FormXamlReader(diagnostics, named, pictures: pictures);
        var form = read.Read(document.Root!);
        return new FormXamlRead(form, read.Version, diagnostics.Items) { Refusal = read.Refusal };
    }

    /// <summary>
    /// Finds where a document's text names a component: the value of the <c>Name</c> attribute of each component of that name, and,
    /// where the name is a menu item's, of each <c>ContextMenu</c> attribute that names it, and, where it is a button's, of the root's
    /// <c>DefaultButtonName</c> and <c>CancelButtonName</c> that name it. A rename of a control replaces these ranges.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="name">The component's name, matched ignoring case.</param>
    /// <returns>
    /// The ranges, in the document's order: one for the <c>Name</c> of each component of the form that <see cref="Read(string)"/> reads with
    /// that name, the root and menu items included, and each element of a control array, which all have the array's name. Pages are among them only
    /// where no other component has the name, as a page's name is one among its MultiPage's pages and not among the form's; and, where a
    /// menu item of the form has the name, one for each <c>ContextMenu</c> attribute, on the form or on a control, that has it; and,
    /// where a button of the form has the name, one for each of <c>DefaultButtonName</c> and <c>CancelButtonName</c> that names it,
    /// without the index of an element of a control array. The
    /// root's <c>Name</c>, where the root has the name, is first, even where the root writes its <c>ContextMenu</c> before it. None where
    /// the document holds no form.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> or <paramref name="name"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// A range covers the attribute's value as the text writes it, between its quotes, character references included. A name kept as
    /// text is not found: a component the model cannot hold (an <see cref="UnmodelledComponent"/>), a property kept as an
    /// <see cref="UnmodelledProperty"/>, a column of a <c>DataGrid</c>, or a comment.
    /// </remarks>
    public static IReadOnlyList<FormXamlNameRange> NameRangesOf(string document, string name)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(name);
        var ranges = new List<FormXamlNameRange>();
        XDocument loaded;
        try
        {
            loaded = Load(document);
        }
        catch (XmlException)
        {
            return ranges;
        }

        var lines = FormXamlText.LineStarts(document);
        var references = new List<FormXamlNameRange>();
        var buttonReferences = new List<FormXamlNameRange>();
        var pages = new List<FormXamlNameRange>();
        var isButton = false;
        var isMenu = false;
        var isRoot = false;
        var form = new FormXamlReader(new FormXamlDiagnosticBag(),
            named: (attribute, component) =>
            {
                if (IsNamed(attribute) && FormXamlText.ValueRange(document, lines, attribute) is { } range)
                {
                    if (ReferenceEquals(component.Class, ComponentClasses.Page))
                    {
                        pages.Add(range);
                        return;
                    }

                    ranges.Add(range);
                    isMenu |= component.Class.Kind == ComponentKind.Menu;
                    isRoot |= component.Class.Kind == ComponentKind.Root;
                    isButton |= component.Class.Has(P.Default);
                }
            },
            referred: attribute =>
            {
                if (attribute.Name.LocalName == P.ContextMenu.Name)
                {
                    if (IsNamed(attribute) && FormXamlText.ValueRange(document, lines, attribute) is { } range)
                        references.Add(range);
                }
                else if (NamesButton(attribute) && FormXamlText.ValueRange(document, lines, attribute) is { } value)
                {
                    // The name alone, without the index of an element of a control array.
                    var index = document.IndexOf('(', value.Offset, value.Length);
                    buttonReferences.Add(index < 0 ? value : value with { Length = index - value.Offset });
                }
            }).Read(loaded.Root!);
        if (form is null)
            return [];
        if (ranges.Count == 0)
            return pages;

        // A ContextMenu names a menu wherever in the document that menu is: what it refers to is known once the whole form is read.
        // The root's Name, which is read first, stays first: the root can write its ContextMenu before its Name.
        if (isMenu)
            ranges.AddRange(references);
        if (isButton)
            ranges.AddRange(buttonReferences);
        var first = isRoot ? 1 : 0;
        ranges.Sort(first, ranges.Count - first, Comparer<FormXamlNameRange>.Create((left, right) => left.Offset.CompareTo(right.Offset)));
        return ranges;

        bool IsNamed(XAttribute attribute) => string.Equals(attribute.Value, name, StringComparison.OrdinalIgnoreCase);

        bool NamesButton(XAttribute attribute)
        {
            var index = attribute.Value.IndexOf('(');
            return string.Equals(index < 0 ? attribute.Value : attribute.Value[..index], name, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Writes a form as a document.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <returns>The document's text, indented, with no XML declaration.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Only the properties a component sets are written. When the document is read, the others have their class's default, or, in the format 2026.1, their
    /// container's value or their class's usual size.
    /// </para>
    /// <para>
    /// A form is written in its own format (<see cref="FormDefinition.Format"/>): a former document is not upgraded by being written. A VB6 form that is
    /// not ported is written as a port writes it.
    /// </para>
    /// <para>
    /// A string that holds a character XML 1.0 does not allow, such as a NUL, is written with that character as a character
    /// reference, which <see cref="Read(string)"/> reads back; another XML reader may refuse it.
    /// </para>
    /// </remarks>
    public static string Write(FormDefinition form) => Written(form, NewFormat, wholePixels: false);

    /// <summary>
    /// Writes a form that a port has read from a VB6 form or a UserForm, with its lengths in whole pixels.
    /// </summary>
    /// <param name="form">The form. It is not changed.</param>
    /// <returns>The document's text, as <see cref="Write"/> writes it, but for the lengths.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Each place and size is rounded to the nearest pixel on its own, a half down: <c>Left</c>, <c>Top</c>, <c>Width</c> and <c>Height</c>,
    /// the area a form or a Frame scrolls and where it is scrolled to, the tabs' size, the width of each column and status bar item, and
    /// the ends of a Line where they are in pixels. A size above 0 is at least 1. A container's scale, such as <c>ScaleWidth</c>, a Line's
    /// ends in another scale, and a font's size in points stay as they are.
    /// </remarks>
    public static string WritePorted(FormDefinition form) => Written(form, NewFormat, wholePixels: true);

    /// <summary>
    /// Writes a form that a port has read from a VB6 form or a UserForm, with its lengths in whole pixels, where its code changes what the document has to say.
    /// </summary>
    /// <param name="form">The form. It is not changed.</param>
    /// <param name="code">What the form's code does to it.</param>
    /// <returns>The document's text, as <see cref="WritePorted(FormDefinition)"/> writes it, but for what <paramref name="code"/> says.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="code"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="code"/> names a component that is not one of <paramref name="form"/>'s.</exception>
    /// <remarks>
    /// A document in a format before 2026.1 is the same whatever the code does.
    /// </remarks>
    public static string WritePorted(FormDefinition form, PortedFormCode code)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(code);
        var components = form.Components.ToHashSet();
        if (code.AlignedControls.Concat(code.AssignedProperties.Select(assigned => assigned.Container)).FirstOrDefault(c => !components.Contains(c)) is { } stranger)
            throw new ArgumentException($"{stranger} is not a component of {form.Name}.", nameof(code));
        return Written(form, NewFormat, wholePixels: true, code);
    }

    // newFormat is what a VB6 form that is not ported is written in.
    internal static string Written(FormDefinition form, FormFormat newFormat, bool wholePixels, PortedFormCode? code = null)
    {
        ArgumentNullException.ThrowIfNull(form);
        var text = new StringBuilder();
        using (var writer = XmlWriter.Create(text, WriterSettings(omitDeclaration: true)))
            FormXamlWriter.Write(writer, form, newFormat, wholePixels, code);
        return text.ToString();
    }

    /// <summary>
    /// Writes a form as a document in a file, encoded as UTF-8 with an XML declaration, replacing the file where it exists.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <param name="path">The file's path.</param>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty, or holds a NUL.</exception>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be accessed.</exception>
    /// <remarks>
    /// What is written is what <see cref="Write"/> writes.
    /// </remarks>
    public static void WriteFile(FormDefinition form, string path)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(path);
        using var stream = File.Create(path);
        using var writer = XmlWriter.Create(stream, WriterSettings(omitDeclaration: false));
        FormXamlWriter.Write(writer, form, NewFormat);
    }

    // New lines in attributes and text are written as character references, so that a reader's normalization keeps a CR and a tab.
    private static XmlWriterSettings WriterSettings(bool omitDeclaration) => new()
    {
        Indent = true,
        IndentChars = "  ",
        NewLineChars = "\n",
        NewLineHandling = NewLineHandling.Entitize,
        CheckCharacters = false,
        OmitXmlDeclaration = omitDeclaration,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
    };
}

/// <summary>
/// What <see cref="FormXaml.Read(string)"/> or <see cref="FormXaml.ReadFile"/> read from a document.
/// </summary>
public sealed class FormXamlRead
{
    internal FormXamlRead(FormDefinition? form, int formatVersion, IReadOnlyList<FormXamlDiagnostic> diagnostics)
    {
        Form = form;
        FormatVersion = formatVersion;
        Diagnostics = diagnostics;
    }

    /// <summary>
    /// The form, or <see langword="null"/> when the document holds none; <see cref="Diagnostics"/> then says why.
    /// </summary>
    public FormDefinition? Form { get; }

    /// <summary>
    /// The <c>FormatVersion</c> of a former document, or 0 where it has none that can be read. A document in the format 2026.1 has none.
    /// </summary>
    public int FormatVersion { get; }

    // Why the document of a later version of RDForms holds no form this one can show: what the platform is told. Null for any other document.
    internal FormDesignerFormatException? Refusal { get; init; }

    /// <summary>
    /// What the read reports, in the order of the document.
    /// </summary>
    public IReadOnlyList<FormXamlDiagnostic> Diagnostics { get; }
}
