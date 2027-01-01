using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using RDCore.SDK.Runtime.Libraries;

namespace RDCore.Forms.Design;

/// <summary>
/// A value a designer offers for a property.
/// </summary>
/// <param name="Value">The value, as a document writes it.</param>
/// <param name="Label">The text to show for it.</param>
public sealed record DesignChoice(string Value, string Label)
{
    /// <summary>
    /// For a system color, the color a form draws it in, as <c>#RRGGBB</c>; <see langword="null"/> for any other value.
    /// </summary>
    public string? Color { get; init; }
}

/// <summary>
/// How a property list edits a property.
/// </summary>
public enum DesignEditor
{
    /// <summary>
    /// The property is not edited in the list, such as a TreeView's items.
    /// </summary>
    None,
    /// <summary>
    /// Any text.
    /// </summary>
    Text,
    /// <summary>
    /// A number, with a point before its decimals.
    /// </summary>
    Number,
    /// <summary>
    /// <c>True</c> or <c>False</c>.
    /// </summary>
    YesNo,
    /// <summary>
    /// One of the property's choices.
    /// </summary>
    Choice,
    /// <summary>
    /// A system colour of the property's choices, or a colour as <c>#RRGGBB</c>.
    /// </summary>
    Color,
    /// <summary>
    /// A font, as the element a document writes: <c>&lt;Font Name="Arial" Size="9" Weight="700" /&gt;</c>. <c>Weight</c>, <c>Italic</c>,
    /// <c>Underline</c>, <c>Strikethrough</c> and <c>Charset</c> can be left out.
    /// </summary>
    Font,
    /// <summary>
    /// The items of a ListBox or a ComboBox, as the rows of a table (<see cref="DesignProperty.Items"/>). <see cref="FormDesign.SetItems"/> sets them.
    /// </summary>
    Items,
    /// <summary>
    /// The sides a control holds on to, each on or off: <c>Left, Top</c>, or <c>None</c>.
    /// </summary>
    Sides,
    /// <summary>
    /// A picture, by the path of its file from the project's folder: <c>assets/app.ico</c>. A document before the format 2026.1 has no such path: its
    /// pictures are <see cref="None"/>.
    /// </summary>
    Picture,
}

/// <summary>
/// A property of the selected controls, as a designer's property list shows it.
/// </summary>
/// <param name="Name">The property's name, in code and in a document.</param>
/// <param name="Category">The title of the group it is listed under.</param>
/// <param name="Description">What it is for, in a sentence.</param>
/// <param name="Value">
/// Its value, as a document writes it: the class's default where the document has none. <see langword="null"/> where the controls' values
/// differ; empty where <paramref name="Editor"/> is <see cref="DesignEditor.None"/> or <see cref="DesignEditor.Items"/>, and for a picture that the
/// document itself holds.
/// </param>
/// <param name="IsDefault">Whether no selected control sets it.</param>
/// <param name="Editor">How it is edited.</param>
/// <param name="Choices">The values to choose from; empty where there is no list of them.</param>
/// <param name="IsReadOnly">
/// Whether a list shows it without a field to change it: the name of a control that has one, its index, a picture before the format 2026.1, a TreeView's items, and the items of
/// several lists that do not have the same.
/// </param>
/// <param name="Display">
/// The text to read for the value, in the culture of the request, where <paramref name="Value"/> does not read well: a font's is
/// <c>MS Sans Serif, 8.25 pt, bold</c>, a list's items are <c>3 items</c>, and a picture that the document itself holds says so. <see langword="null"/> where <paramref name="Value"/> does, or is
/// <see langword="null"/>.
/// </param>
public sealed record DesignProperty(
    string Name, string Category, string Description, string? Value, bool IsDefault, DesignEditor Editor, IReadOnlyList<DesignChoice> Choices,
    bool IsReadOnly, string? Display = null)
{
    /// <summary>
    /// The font, where <see cref="Editor"/> is <see cref="DesignEditor.Font"/>; <see langword="null"/> where the controls' fonts differ, and for
    /// any other property.
    /// </summary>
    /// <remarks>
    /// Its size is in points, and is the one it is drawn at (<see cref="FormFont.AtDrawnSize"/>).
    /// </remarks>
    public FormFont? Font { get; init; }

    /// <summary>
    /// Whether the value is that of what holds the control, such as the form's background color, for every selected control. <see cref="IsDefault"/> is
    /// <see langword="true"/> too.
    /// </summary>
    public bool IsInherited { get; init; }

    /// <summary>
    /// The items, where <see cref="Editor"/> is <see cref="DesignEditor.Items"/>; <see langword="null"/> where the controls' items differ, and for any
    /// other property.
    /// </summary>
    public DesignItems? Items { get; init; }

    /// <summary>
    /// The extensions of the files to choose from, without a dot, where <see cref="Editor"/> is <see cref="DesignEditor.Picture"/>: <c>ico</c> and
    /// <c>cur</c> for a form's <c>Icon</c>. Empty for any other property.
    /// </summary>
    public IReadOnlyList<string> PictureExtensions { get; init; } = [];
}

/// <summary>
/// The items of a list, as a table.
/// </summary>
/// <param name="Columns">
/// The columns, in the order to show them: <c>Text</c>, <c>Value</c>, <c>Name</c> and <c>Tag</c>. The <see cref="DesignProperty.Value"/> of each is the
/// one an item has where it is given none.
/// </param>
/// <param name="Rows">The items, in the document's order.</param>
/// <param name="Note">
/// What to say above the items, in a sentence: that a list which is <c>Sorted</c> shows them in another order. <see langword="null"/> for nothing.
/// </param>
public sealed record DesignItems(IReadOnlyList<DesignProperty> Columns, IReadOnlyList<DesignItem> Rows, string? Note);

/// <summary>
/// An item of a list, as a row of a table.
/// </summary>
/// <param name="From">The number of its row in <see cref="DesignItems.Rows"/>, from 0; <see langword="null"/> for an item to add.</param>
/// <param name="Values">
/// Its values by the name of their column, without the <c>{}</c> that a document writes before a brace; <see langword="null"/> for one that the item is
/// not given. The items of a document have every column. In an item to set, a value that is left out stays as the document has it.
/// </param>
public sealed record DesignItem(int? From, IReadOnlyDictionary<string, string?> Values);

/// <summary>
/// An event of a control or of the form, as a designer lists it.
/// </summary>
/// <param name="Name">The event's name.</param>
/// <param name="Description">
/// What the event is, in a sentence; <see langword="null"/> where the library has none in the culture of the request. The library has none in
/// French, and none for the events that VB6's controls do not have.
/// </param>
/// <param name="IsDefault">Whether it is the event whose handler a double click opens.</param>
/// <param name="Parameters">
/// The event's parameters, in the order a handler declares them: those of the <see cref="RDFormsLibraries.RDForms"/> library. The
/// <c>Index</c> that a control array's handler has first is not one of them.
/// </param>
public sealed record DesignEvent(string Name, string? Description, bool IsDefault, IReadOnlyList<ParameterDescription> Parameters);

/// <summary>
/// A class of the designer's toolbox.
/// </summary>
/// <param name="ClassName">The class's name, as a document's element: <c>TextBox</c>.</param>
/// <param name="Label">The name to show.</param>
/// <param name="Group">The title of its group.</param>
/// <param name="Width">The width of a new one, in pixels.</param>
/// <param name="Height">The height of a new one, in pixels.</param>
/// <param name="IsContainer">Whether it holds other controls.</param>
/// <param name="CanMove">Whether it has a place that a user sets.</param>
/// <param name="CanResize">Whether it has a size that a user sets.</param>
/// <param name="Icon">
/// The class's icon: SVG path data in a box of 16 by 16, filled by the nonzero rule, in the color of the user interface's theme.
/// </param>
public sealed record DesignClass(
    string ClassName, string Label, string Group, double Width, double Height, bool IsContainer, bool CanMove, bool CanResize, string Icon)
{
    /// <summary>
    /// Whether it is one of the four panels: StackPanel, WrapPanel, GridPanel and DockPanel. Only a form of the format 2026.1 holds them.
    /// </summary>
    public bool IsPanel { get; init; }

    /// <summary>
    /// Whether a toolbox offers it for a new control. It is <see langword="false"/> for a <c>TabStrip</c> alone, whose place a <c>MultiPage</c> takes: a form that
    /// has one is shown and edited as any other.
    /// </summary>
    public bool IsOffered { get; init; } = true;
}

/// <summary>
/// A control's new place and size, in pixels.
/// </summary>
/// <param name="Control">The control, or <see langword="null"/> for the form, which takes its size alone.</param>
/// <param name="Left">Its left edge, in its container.</param>
/// <param name="Top">Its top edge, in its container.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
public sealed record DesignMove(DesignControl? Control, double Left, double Top, double Width, double Height);

/// <summary>
/// A way to arrange controls: all but the last two follow one of them.
/// </summary>
public enum DesignArrangement
{
    /// <summary>
    /// None, which is refused.
    /// </summary>
    None,
    /// <summary>
    /// The left edges in line.
    /// </summary>
    Lefts,
    /// <summary>
    /// The centres in line, one above the other.
    /// </summary>
    Centers,
    /// <summary>
    /// The right edges in line.
    /// </summary>
    Rights,
    /// <summary>
    /// The top edges in line.
    /// </summary>
    Tops,
    /// <summary>
    /// The middles in line, side by side.
    /// </summary>
    Middles,
    /// <summary>
    /// The bottom edges in line.
    /// </summary>
    Bottoms,
    /// <summary>
    /// One width.
    /// </summary>
    Widths,
    /// <summary>
    /// One height.
    /// </summary>
    Heights,
    /// <summary>
    /// One width and one height.
    /// </summary>
    Sizes,
    /// <summary>
    /// Equal gaps from left to right, in whole pixels, between the two at the ends, which stay.
    /// </summary>
    SpaceAcross,
    /// <summary>
    /// Equal gaps from top to bottom, in whole pixels, between the two at the ends, which stay.
    /// </summary>
    SpaceDown,
}

/// <summary>
/// A replacement of a part of a document's text.
/// </summary>
/// <param name="Offset">Where the part starts, in UTF-16 code units.</param>
/// <param name="Length">The part's length; 0 to insert.</param>
/// <param name="Text">The text that replaces it.</param>
public sealed record DesignTextEdit(int Offset, int Length, string Text);

/// <summary>
/// What an action of a designer does to a document's text.
/// </summary>
/// <param name="Edits">
/// The replacements, in the text's order and none over another, all against the text the action was given. Empty where nothing changes.
/// </param>
/// <param name="Select">The controls to select afterwards; none for the form.</param>
/// <param name="Problem">Why the action is refused, in a sentence; <see langword="null"/> where it is not.</param>
public sealed record DesignEdit(IReadOnlyList<DesignTextEdit> Edits, IReadOnlyList<DesignControl> Select, string? Problem);

/// <summary>
/// The text that copies controls.
/// </summary>
/// <param name="Elements">The elements of the controls; empty where there is a problem.</param>
/// <param name="Problem">Why the controls cannot be copied, in a sentence; <see langword="null"/> where they can.</param>
public sealed record DesignCopy(string Elements, string? Problem);

/// <summary>
/// Where a control's element is in a document's text, from its start tag to its end tag, and the control's place in the tab order.
/// </summary>
/// <param name="Control">The control, or <see langword="null"/> for the form.</param>
/// <param name="Offset">The offset of the element's first character, in UTF-16 code units.</param>
/// <param name="Length">The element's length, what it holds included.</param>
public sealed record DesignElement(DesignControl? Control, int Offset, int Length)
{
    /// <summary>
    /// The control's place in the order Tab goes through the form in, from 0; <see langword="null"/> where its class has no <c>TabIndex</c>.
    /// </summary>
    /// <remarks>
    /// It is the running form's order, one across the whole form, with every tie and gap of the document settled. It differs from the
    /// <c>TabIndex</c> that the document writes where that one is shared, or leaves a place empty.
    /// </remarks>
    public int? TabIndex { get; init; }

    /// <summary>
    /// Whether Tab stops at the control: its <c>TabStop</c>. <see langword="false"/> where its class has none, as a Label's or a Frame's.
    /// </summary>
    public bool IsTabStop { get; init; }
}
