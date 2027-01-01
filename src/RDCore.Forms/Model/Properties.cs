// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using System.Collections.Immutable;
using RDCore.Forms.Menus;
using RDCore.SDK.Workspace.Pictures;

namespace RDCore.Forms.Model;

/// <summary>
/// The properties of VB's intrinsic forms and controls that a designer file sets, with their VB6 defaults, and the few that only a
/// running program sets, such as a TextBox's <see cref="SelStart"/>.
/// </summary>
/// <remarks>
/// <para>
/// A component's name and its control-array index are not properties here: they are <see cref="ComponentInstance.Name"/> and
/// <see cref="ComponentInstance.Index"/>. Where two classes have a property of the same name with different types, there is one
/// definition per type, such as <see cref="TriStateValue"/> and <see cref="OptionButtonValue"/>. A picture is held as the bytes of
/// its image file.
/// </para>
/// <para>
/// A number has the range of its VB type: a <see cref="short"/> is an Integer and an <see cref="int"/> a Long. A
/// <see cref="double"/> property, such as <see cref="Left"/>, is a Single in VB6: the VB6 import refuses a value outside a Single's
/// range. The <c>RDForms</c> library declares one that is a length in pixels as a Double.
/// </para>
/// </remarks>
public static class Properties
{
    /// <summary>
    /// A control's left edge in its container, in pixels whatever the container's scale; a form's client area's left edge on the
    /// screen, in pixels, where code reads the whole window's. A program's code reads it in its own unit: see <see cref="CodeUnits"/>. An
    /// aligned control keeps the one its <see cref="AlignLayout"/> gives it.
    /// </summary>
    public static readonly PropertyDefinition<double> Left = new("Left", PropertyCategory.Position)
    {
        Coerce = (component, left) => AlignLayout.Kept(component, Left!, left),
    };

    /// <summary>
    /// A control's top edge in its container, in pixels whatever the container's scale; a form's client area's top edge on the
    /// screen, in pixels, where code reads the whole window's. A program's code reads it in its own unit: see <see cref="CodeUnits"/>. An
    /// aligned control keeps the one its <see cref="AlignLayout"/> gives it.
    /// </summary>
    public static readonly PropertyDefinition<double> Top = new("Top", PropertyCategory.Position)
    {
        Coerce = (component, top) => AlignLayout.Kept(component, Top!, top),
    };

    /// <summary>
    /// A control's width, in pixels whatever its container's scale; a form's client area's width, in pixels, where code reads the whole
    /// window's. A program's code reads it in its own unit: see <see cref="CodeUnits"/>. A PictureBox aligned to the top or the bottom keeps the form's, and a
    /// form stays within its <see cref="MinWidth"/> and its <see cref="MaxWidth"/>.
    /// </summary>
    public static readonly PropertyDefinition<double> Width = new("Width", PropertyCategory.Position)
    {
        Coerce = (component, width) => AlignLayout.Kept(component, Width!, FormLimits.Within(component, Width!, width)),
    };

    /// <summary>
    /// A control's height, in pixels whatever its container's scale; a form's client area's height, in pixels, where code reads the whole
    /// window's. A program's code reads it in its own unit: see <see cref="CodeUnits"/>. A PictureBox aligned to the left or the right keeps the one its
    /// <see cref="AlignLayout"/> gives it, and a form stays within its <see cref="MinHeight"/> and its <see cref="MaxHeight"/>.
    /// </summary>
    public static readonly PropertyDefinition<double> Height = new("Height", PropertyCategory.Position)
    {
        Coerce = (component, height) => AlignLayout.Kept(component, Height!, FormLimits.Within(component, Height!, height)),
    };

    /// <summary>
    /// The smallest width of a form, as its <see cref="Width"/> is measured: the inside's in the model and in a document, and the whole window's for a
    /// program's code. 0, the default, sets no limit.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A <see cref="Width"/> set below it is this one, without an error, and raising it above the form's width widens the form. It wins over a smaller
    /// <see cref="MaxWidth"/>. A minimised form ignores it, and a form that is minimised or maximised takes a new one as it is restored.
    /// </para>
    /// <para>
    /// A form in a format before 2026.1 has no limits, and any value but 0 is refused there.
    /// </para>
    /// </remarks>
    public static readonly PropertyDefinition<double> MinWidth = Limit("MinWidth");

    /// <summary>
    /// The smallest height of a form, as its <see cref="Height"/> is measured. 0, the default, sets no limit. It bounds the height as
    /// <see cref="MinWidth"/> bounds the width.
    /// </summary>
    public static readonly PropertyDefinition<double> MinHeight = Limit("MinHeight");

    /// <summary>
    /// The largest width of a form, as its <see cref="Width"/> is measured. 0, the default, sets no limit. A <see cref="Width"/> set above it is this one,
    /// without an error, and lowering it below the form's width narrows the form.
    /// </summary>
    /// <remarks>
    /// A larger <see cref="MinWidth"/> wins over it. A maximised form gets no wider than it, and a form that is minimised or maximised takes a new one as it is
    /// restored. A form in a format before 2026.1 has no limits, and any value but 0 is refused there.
    /// </remarks>
    public static readonly PropertyDefinition<double> MaxWidth = Limit("MaxWidth");

    /// <summary>
    /// The largest height of a form, as its <see cref="Height"/> is measured. 0, the default, sets no limit. It bounds the height as
    /// <see cref="MaxWidth"/> bounds the width.
    /// </summary>
    /// <remarks>
    /// A maximised form gets no higher than it.
    /// </remarks>
    public static readonly PropertyDefinition<double> MaxHeight = Limit("MaxHeight");

    private static PropertyDefinition<double> Limit(string name) => new(name, PropertyCategory.Position)
    {
        Valid = static limit => limit >= 0 && double.IsFinite(limit),
        ValidOn = static (component, limit) => component.Format == FormFormat.V2026_1 || limit == 0,
        Takes = new("NumberAtLeast", 0),
    };

    /// <summary>
    /// The unit of a form's or a PictureBox's scale, pixels unless it is set: the unit of its <c>ScaleLeft</c>, <c>ScaleTop</c>,
    /// <c>ScaleWidth</c> and <c>ScaleHeight</c>, and of the ends of the Lines it holds. Its controls' positions and sizes are in pixels
    /// whatever its scale.
    /// A value that is not a <see cref="Model.ScaleMode"/> is refused.
    /// </summary>
    public static readonly PropertyDefinition<ScaleMode> ScaleMode = new("ScaleMode", PropertyCategory.Position, Model.ScaleMode.Pixel)
    {
        Valid = static mode => Enum.IsDefined(mode),
    };

    /// <summary>
    /// The horizontal coordinate of a form's or a PictureBox's inside left edge, in its own scale.
    /// </summary>
    public static readonly PropertyDefinition<double> ScaleLeft = new("ScaleLeft", PropertyCategory.Position);

    /// <summary>
    /// The vertical coordinate of a form's or a PictureBox's inside top edge, in its own scale.
    /// </summary>
    public static readonly PropertyDefinition<double> ScaleTop = new("ScaleTop", PropertyCategory.Position);

    /// <summary>
    /// The inside width of a form or a PictureBox, in its own scale. A designer file writes it for every Form, UserControl and
    /// PropertyPage; in a scale other than <see cref="Model.ScaleMode.User"/> it follows from the component's size
    /// (<see cref="Drawing.ScaleRules"/>). A program cannot set it to 0; a negative
    /// width runs the scale right to left. While a form is minimised, it reads 0 in a unit scale and keeps its value in a user scale, and a
    /// program cannot set it (380).
    /// </summary>
    public static readonly PropertyDefinition<double> ScaleWidth = new("ScaleWidth", PropertyCategory.Position)
    {
        Valid = static width => width != 0,
        Takes = new("NotZero"),
        ValidOn = HasAnInside,
    };

    /// <summary>
    /// The inside height of a form or a PictureBox, in its own scale. A designer file writes it for every Form, UserControl and
    /// PropertyPage; in a scale other than <see cref="Model.ScaleMode.User"/> it follows from the component's size
    /// (<see cref="Drawing.ScaleRules"/>). A program cannot set it to 0; a negative
    /// height runs the scale bottom to top. While a form is minimised, it reads 0 in a unit scale and keeps its value in a user scale, and a
    /// program cannot set it (380).
    /// </summary>
    public static readonly PropertyDefinition<double> ScaleHeight = new("ScaleHeight", PropertyCategory.Position)
    {
        Valid = static height => height != 0,
        Takes = new("NotZero"),
        ValidOn = HasAnInside,
    };

    // Whether a component has an inside for a scale of its own: a form's window has none while it is minimised.
    private static bool HasAnInside(ComponentInstance component, double scale) =>
        !component.Class.Has(WindowState) || component.Get(WindowState) != Model.WindowState.Minimized || component.Get(Width) != 0;

    /// <summary>
    /// The text of a form's title bar, a property page's tab, a button's face, a label, a frame's title or a menu item, or the text
    /// beside a check box or an option button. A StatusBar's covers its items, until it is "". A CommonDialog's is the title of its dialog;
    /// empty, the system gives the dialog its own.
    /// </summary>
    public static readonly PropertyDefinition<string> Caption = new("Caption", PropertyCategory.Appearance, "");

    /// <summary>
    /// A string of the program's own, attached to the component.
    /// </summary>
    public static readonly PropertyDefinition<string> Tag = new("Tag", PropertyCategory.Misc, "");

    /// <summary>
    /// Whether the component is shown while the program runs.
    /// </summary>
    public static readonly PropertyDefinition<bool> Visible = new("Visible", PropertyCategory.Behavior, true);

    /// <summary>
    /// How solid a control is drawn, a Single from 0, not seen, to 1, solid, the default: an RD-VBA addition. The whole control is drawn that solid,
    /// its background, border, caption and picture, and the controls it holds with it. A control at 0 still takes the mouse and raises its mouse
    /// events; only <see cref="Visible"/> False stops that. Its place among the other controls is unchanged. A value outside 0 to 1 is refused (380).
    /// </summary>
    public static readonly PropertyDefinition<double> Opacity =
        new("Opacity", PropertyCategory.Appearance, 1d)
        {
            Valid = static opacity => opacity is >= LeastOpacity and <= MostOpacity,
            Takes = new("NumberBetween", LeastOpacity, MostOpacity),
        };

    private const double LeastOpacity = 0, MostOpacity = 1;

    /// <summary>
    /// Whether the component responds to the user.
    /// </summary>
    public static readonly PropertyDefinition<bool> Enabled = new("Enabled", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether moving the focus to the control validates the control that loses it.
    /// </summary>
    public static readonly PropertyDefinition<bool> CausesValidation = new("CausesValidation", PropertyCategory.Behavior, true);

    /// <summary>
    /// The pointer shown over the component.
    /// </summary>
    public static readonly PropertyDefinition<MousePointer> MousePointer = new("MousePointer", PropertyCategory.Behavior, Model.MousePointer.Default);

    /// <summary>
    /// Whether the component's text and layout read right to left.
    /// </summary>
    public static readonly PropertyDefinition<bool> RightToLeft = new("RightToLeft", PropertyCategory.Behavior) { IsInheritable = true };

    /// <summary>
    /// The colours a form is drawn in, an RD-VBA addition: its system colours and the theme's own parts. A colour set as RGB stays as set.
    /// </summary>
    /// <remarks>
    /// A form in the format 2026.1 that sets none follows the desktop (<see cref="FormTheme.System"/>). A form in an earlier format that sets none reads
    /// <see cref="FormTheme.Light"/>. A VB6 form that is not ported has no theme: it reads <see cref="FormTheme.Light"/>, and any other value is refused.
    /// </remarks>
    public static readonly PropertyDefinition<FormTheme> Theme = new("Theme", PropertyCategory.Appearance)
    {
        Valid = static theme => Enum.IsDefined(theme),
        ValidOn = static (component, theme) => component.Format != FormFormat.VB6 || theme == FormTheme.Light,
        Read = static component => component.SetValues.TryGetValue(Theme!, out var set) ? (FormTheme)set!
            : component.Format == FormFormat.V2026_1 ? FormTheme.System : FormTheme.Light,
    };

    /// <summary>
    /// The tooltip shown when the pointer rests on the control. No tooltip is shown when it is empty.
    /// </summary>
    public static readonly PropertyDefinition<string> ToolTipText = new("ToolTipText", PropertyCategory.Misc, "");

    /// <summary>
    /// The context number of the component's help topic.
    /// </summary>
    public static readonly PropertyDefinition<int> HelpContextID = new("HelpContextID", PropertyCategory.Misc);

    /// <summary>
    /// The context number of the control's "What's This?" help topic.
    /// </summary>
    public static readonly PropertyDefinition<int> WhatsThisHelpID = new("WhatsThisHelpID", PropertyCategory.Misc);

    /// <summary>
    /// The font of the component's text. A component holds a font at the size VB6 draws it at, <see cref="FormFont.AtDrawnSize"/>, as
    /// VB6 holds it: MS Sans Serif set to 8 points holds 8.25, and a font that takes another name then is drawn from 8.25.
    /// </summary>
    /// <remarks>
    /// On a form in the format 2026.1, each part of the font that a control does not set is its container's (<see cref="FormFontParts"/>).
    /// </remarks>
    public static readonly PropertyDefinition<FormFont> Font = new("Font", PropertyCategory.Appearance, FormFont.Default)
    {
        Coerce = (_, font) => font.AsHeld(),
        IsInheritable = true,
    };

    /// <summary>
    /// How the control aligns its text, or its caption. A CheckBox and an OptionButton align their caption in the room their box leaves, and a
    /// ToggleButton's is centred by default.
    /// </summary>
    public static readonly PropertyDefinition<TextAlignment> Alignment = new("Alignment", PropertyCategory.Appearance);

    /// <summary>
    /// Whether the control is drawn flat or with a three-dimensional edge, and which one.
    /// </summary>
    /// <remarks>
    /// Raised, Etched and Bump are for a class that has a <see cref="BorderStyle"/> or an <see cref="InsideBorderStyle"/>: a program that gives
    /// one to another class gets error 380. A TextBox, a ListBox and a ComboBox draw their border the same for each, and a form draws none.
    /// </remarks>
    public static readonly PropertyDefinition<Appearance> Appearance = new("Appearance", PropertyCategory.Appearance, Model.Appearance.ThreeD)
    {
        Valid = Enum.IsDefined,
        ValidOn = static (component, appearance) => appearance is Model.Appearance.Flat or Model.Appearance.ThreeD
            || HasABorder(component.Class),
    };

    private static bool HasABorder(ComponentClass componentClass) => componentClass.Has(BorderStyle) || componentClass.Has(InsideBorderStyle);

    /// <summary>
    /// Whether the control resizes itself to fit its contents: its caption, its text or its picture. False by default, and True on an Image,
    /// which takes its picture's size where its <see cref="PictureSizeMode"/> is Clip.
    /// </summary>
    /// <remarks>
    /// The control takes the size as a program or a designer sets what it fits to, and keeps the size its form's file gives it until then.
    /// </remarks>
    public static readonly PropertyDefinition<bool> AutoSize = new("AutoSize", PropertyCategory.Position);

    /// <summary>
    /// The control's border.
    /// </summary>
    public static readonly PropertyDefinition<BorderStyle> BorderStyle = new("BorderStyle", PropertyCategory.Appearance, Model.BorderStyle.None);

    /// <summary>
    /// The colour of the component's text and drawing.
    /// </summary>
    public static readonly PropertyDefinition<FormColor> ForeColor = new("ForeColor", PropertyCategory.Appearance, FormColor.FromSystem(SystemColor.ButtonText))
    {
        IsInheritable = true,
    };

    /// <summary>
    /// The colour of the component's background.
    /// </summary>
    public static readonly PropertyDefinition<FormColor> BackColor = new("BackColor", PropertyCategory.Appearance, FormColor.FromSystem(SystemColor.ButtonFace))
    {
        IsInheritable = true,
    };

    /// <summary>
    /// Whether an ampersand in a Label's caption marks the next character as its access key.
    /// </summary>
    public static readonly PropertyDefinition<bool> UseMnemonic = new("UseMnemonic", PropertyCategory.Appearance, true);

    /// <summary>
    /// Whether a Label whose <see cref="AutoSize"/> is set grows down, wrapping its caption at its width, or across, keeping its caption
    /// on one line: it has no effect on a Label when <see cref="AutoSize"/> is not set. Whether a CommandButton, a CheckBox, an OptionButton or
    /// a ToggleButton wraps its caption, which only a ToggleButton does by default, and grows down where <see cref="AutoSize"/> is set. Whether a
    /// TextBox that is <see cref="MultiLine"/> wraps its lines, as it does by default. A multi-line TextBox with a horizontal scroll bar wraps none.
    /// </summary>
    public static readonly PropertyDefinition<bool> WordWrap = new("WordWrap", PropertyCategory.Appearance);

    /// <summary>
    /// The edge of its form a PictureBox, a Data control, a ProgressBar, a StatusBar or an <c>Alignable</c> UserControl is docked to: see <see cref="AlignLayout"/>.
    /// Setting it on a box in another container, or to <see cref="Model.Align.None"/> on a box of an MDI form, leaves it as it was.
    /// </summary>
    public static readonly PropertyDefinition<Align> Align = new("Align", PropertyCategory.Position)
    {
        Valid = Enum.IsDefined,
        Coerce = AlignLayout.Taken,
    };

    /// <summary>
    /// The sides of its container a control is held to: the left and the top by default. Held to one side, it keeps its size and its distance from that
    /// side as the container is resized; held to two opposite sides, it keeps both distances, and its size follows; held to neither, its centre keeps
    /// its distance from the middle.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Setting it moves nothing: the distances are those the control has then. A docked control keeps it, and does not read it.
    /// </para>
    /// <para>
    /// A form in a format before 2026.1, and a VB6 form that is not ported, hold a control to the left and the top alone, and any other value is refused there.
    /// </para>
    /// </remarks>
    public static readonly PropertyDefinition<AnchorSides> Anchor = new("Anchor", PropertyCategory.Position, AnchorSides.Left | AnchorSides.Top)
    {
        Valid = sides => (sides & ~(AnchorSides.Left | AnchorSides.Top | AnchorSides.Right | AnchorSides.Bottom)) == 0,
        ValidOn = (component, sides) => component.Format == FormFormat.V2026_1 || sides == (AnchorSides.Left | AnchorSides.Top),
        Takes = new("Anchor"),
    };

    /// <summary>
    /// A control's distances from the sides of the room it is in: what its container has inside, less what its docked neighbours take. 0 by default.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The left and the top ones place a control that has no <see cref="Left"/> or <see cref="Top"/> of its own: none in its document, and none that code set.
    /// The right and the bottom ones hold a control on those sides. For each of these sides that <see cref="Anchor"/> names, setting the distance moves the
    /// control to it, and the distance reads how far the control is from that side.
    /// </para>
    /// <para>
    /// A form in a format before 2026.1, and a VB6 form that is not ported, have no margins, and any value but 0 is refused there.
    /// </para>
    /// </remarks>
    public static readonly PropertyDefinition<ControlMargin> Margin = new("Margin", PropertyCategory.Position)
    {
        Valid = margin => double.IsFinite(margin.Left) && double.IsFinite(margin.Top) && double.IsFinite(margin.Right) && double.IsFinite(margin.Bottom),
        ValidOn = (component, margin) => component.Format == FormFormat.V2026_1 || margin == default,
        Read = FormLayout.MarginOf,
        Takes = new("Margin"),
    };

    /// <summary>
    /// The edge of its container a control is docked to, which it takes whole, with its own thickness. Docked controls take their edges in the order of the
    /// document, the first one outermost, and a hidden one takes no room. A StatusBar is docked to the bottom by default, and any other control to nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Its values have the numbers of <see cref="Align"/>. Setting it to <see cref="DockSide.None"/> leaves the control where it is. A PictureBox and the other
    /// controls that have an <see cref="Align"/> are always docked on an MDI form.
    /// </para>
    /// <para>
    /// On a form in a format before 2026.1, and on a VB6 form that is not ported, it is the control's <see cref="Align"/>, and a control that has none
    /// takes <see cref="DockSide.None"/> alone.
    /// </para>
    /// </remarks>
    public static readonly PropertyDefinition<DockSide> Dock = new("Dock", PropertyCategory.Position)
    {
        Valid = Enum.IsDefined,
        ValidOn = (component, side) => side == DockSide.None || component.Format == FormFormat.V2026_1 || component.Class.Has(Align),
        Coerce = FormLayout.Taken,
        Read = FormLayout.DockOf,
        Assign = (component, side) => component.Format != FormFormat.V2026_1 && component.Class.Has(Align)
            ? [[(Align, (Align)side)]]
            : [[(Dock!, side)]],
    };

    /// <summary>
    /// The row of its GridPanel's cells a control is in, from 0. A row past the last one is the last one, and a docked control is in no cell.
    /// </summary>
    /// <remarks>
    /// A form in a format before 2026.1, and a VB6 form that is not ported, have no cells, and any value but 0 is refused there.
    /// </remarks>
    public static readonly PropertyDefinition<short> GridRow = new("GridRow", PropertyCategory.Position)
    {
        Valid = row => row >= 0,
        ValidOn = (component, row) => component.Format == FormFormat.V2026_1 || row == 0,
        Takes = new("WholeNumberAtLeast", 0),
    };

    /// <summary>
    /// The column of its GridPanel's cells a control is in, from 0. A column past the last one is the last one, and a docked control is in no cell.
    /// </summary>
    /// <remarks>
    /// A form in a format before 2026.1, and a VB6 form that is not ported, have no cells, and any value but 0 is refused there.
    /// </remarks>
    public static readonly PropertyDefinition<short> GridColumn = new("GridColumn", PropertyCategory.Position)
    {
        Valid = column => column >= 0,
        ValidOn = (component, column) => component.Format == FormFormat.V2026_1 || column == 0,
        Takes = new("WholeNumberAtLeast", 0),
    };

    /// <summary>
    /// The distances between a panel's sides and the area it places its children in, in pixels. 0 by default.
    /// </summary>
    public static readonly PropertyDefinition<ControlMargin> Padding = new("Padding", PropertyCategory.Position)
    {
        Valid = padding => IsDistance(padding.Left) && IsDistance(padding.Top) && IsDistance(padding.Right) && IsDistance(padding.Bottom),
        Takes = new("Padding"),
    };

    /// <summary>
    /// The distance between two children of a StackPanel or a WrapPanel, and between two lines of a WrapPanel, in pixels. 0 by default.
    /// </summary>
    public static readonly PropertyDefinition<double> Spacing = new("Spacing", PropertyCategory.Position)
    {
        Valid = IsDistance,
        Takes = new("Distance"),
    };

    /// <summary>
    /// Which way a StackPanel or a WrapPanel places its children, named <c>Orientation</c>: a StackPanel from top to bottom by default, and a WrapPanel
    /// from left to right.
    /// </summary>
    public static readonly PropertyDefinition<PanelOrientation> PanelOrientation =
        new("Orientation", PropertyCategory.Appearance, Model.PanelOrientation.Vertical) { Valid = Enum.IsDefined };

    /// <summary>
    /// The heights of a GridPanel's rows, with commas between them: a number of pixels, <c>Auto</c> for the height its controls ask for, or <c>*</c> for a
    /// share of what the other rows leave, such as <c>2*</c> for two shares. Empty, the default, is one row as high as the panel.
    /// </summary>
    public static readonly PropertyDefinition<string> RowHeights = new("RowHeights", PropertyCategory.Position, "")
    {
        Valid = TrackLength.IsList,
        Takes = new("GridLengths"),
    };

    /// <summary>
    /// The widths of a GridPanel's columns, written as its <see cref="RowHeights"/> are. Empty, the default, is one column as wide as the panel.
    /// </summary>
    public static readonly PropertyDefinition<string> ColumnWidths = new("ColumnWidths", PropertyCategory.Position, "")
    {
        Valid = TrackLength.IsList,
        Takes = new("GridLengths"),
    };

    private static bool IsDistance(double value) => double.IsFinite(value) && value >= 0;

    /// <summary>
    /// Whether a form or a PictureBox keeps what its drawing methods draw and raises no Paint event. RDForms keeps the drawing either
    /// way; where this is False, it raises Paint.
    /// </summary>
    public static readonly PropertyDefinition<bool> AutoRedraw = new("AutoRedraw", PropertyCategory.Behavior);

    /// <summary>
    /// Whether the text a form's or a PictureBox's <c>Print</c> method draws leaves what is under it. Where it is False, each line's
    /// cell is filled with the <c>BackColor</c> first. True by default. A UserControl has it too, as VB6 lists it.
    /// </summary>
    public static readonly PropertyDefinition<bool> FontTransparent = new("FontTransparent", PropertyCategory.Appearance, true);

    /// <summary>
    /// The width in pixels of a Line, of a Shape's border, and of the lines the drawing methods of a form, a PictureBox or a
    /// UserControl draw: VB's <c>BorderWidth</c> and <c>DrawWidth</c>.
    /// </summary>
    public static readonly PropertyDefinition<short> LineWidth = new("LineWidth", PropertyCategory.Appearance, 1);

    /// <summary>
    /// How a form's or a PictureBox's drawing methods draw their lines.
    /// </summary>
    public static readonly PropertyDefinition<DrawStyle> DrawStyle = new("DrawStyle", PropertyCategory.Appearance, Model.DrawStyle.Solid);

    /// <summary>
    /// The picture the component shows, as the bytes of its image file (a bitmap, icon, cursor, GIF, JPEG or metafile), or
    /// <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> Picture = new("Picture", PropertyCategory.Appearance, null);

    /// <summary>
    /// Where a Label, a ToggleButton or a Graphical CommandButton draws its <see cref="Picture"/> against its caption, as MSForms' controls
    /// of those names have it: an RD-VBA addition on a Label and a CommandButton. <see cref="Model.PicturePosition.AboveCenter"/> by default.
    /// A CommandButton uses it only where it is set, and keeps VB6's layout where it is not.
    /// </summary>
    public static readonly PropertyDefinition<PicturePosition> PicturePosition =
        new("PicturePosition", PropertyCategory.Appearance, Model.PicturePosition.AboveCenter) { Valid = Enum.IsDefined };

    /// <summary>
    /// The picture a graphical button shows in place of its <see cref="Picture"/> while it is pressed, checked or selected, as the bytes
    /// of its image file, or <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> DownPicture = new("DownPicture", PropertyCategory.Appearance, null);

    /// <summary>
    /// The picture a graphical button shows in place of its <see cref="Picture"/> while it is disabled, as the bytes of its image file,
    /// or <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> DisabledPicture = new("DisabledPicture", PropertyCategory.Appearance, null);

    /// <summary>
    /// The colour a graphical button or an ImageList leaves out of its pictures where <see cref="UseMaskColor"/> is set: a button's
    /// pixels of exactly this colour show its face. Silver (<c>&amp;H00C0C0C0&amp;</c>) by default.
    /// </summary>
    public static readonly PropertyDefinition<FormColor> MaskColor = new("MaskColor", PropertyCategory.Appearance, FormColor.FromRgb(0xC0, 0xC0, 0xC0));

    /// <summary>
    /// Whether a graphical button or an ImageList leaves its <see cref="MaskColor"/> out of its pictures; False by default for a
    /// button, True for an ImageList. A button draws an icon or a cursor whole either way.
    /// </summary>
    public static readonly PropertyDefinition<bool> UseMaskColor = new("UseMaskColor", PropertyCategory.Appearance);

    /// <summary>
    /// The icon a form shows in its title bar, as the bytes of its icon or cursor file, or <see langword="null"/> for none. Any other
    /// picture, and one <see cref="FormPictures.Inspect"/> refuses, is not an icon.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> Icon = new("Icon", PropertyCategory.Appearance, null)
    {
        Takes = new("IconOrCursor"),
        Valid = bytes => FormPictures.Inspect(bytes, out var info) is null && info.Format is PictureFormat.Icon or PictureFormat.Cursor,
    };

    /// <summary>
    /// The pointer shown when <see cref="MousePointer"/> is <see cref="Model.MousePointer.Custom"/>, as the bytes of its icon or cursor
    /// file, or <see langword="null"/> for none. Any other picture, and one <see cref="FormPictures.Inspect"/> refuses, is refused, as
    /// VB6 refuses a bitmap with 380.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> MouseIcon = new("MouseIcon", PropertyCategory.Behavior, null)
    {
        Takes = new("IconOrCursor"),
        Valid = bytes => FormPictures.Inspect(bytes, out var info) is null && info.Format is PictureFormat.Icon or PictureFormat.Cursor,
    };

    /// <summary>
    /// The image shown while the control is dragged, as the bytes of its icon file, or <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> DragIcon = new("DragIcon", PropertyCategory.Behavior, null);

    /// <summary>
    /// How a placed UserControl is dragged: its extender's <c>DragMode</c>.
    /// </summary>
    public static readonly PropertyDefinition<DragMode> DragMode = new("DragMode", PropertyCategory.Behavior);

    /// <summary>
    /// The letters a UserControl answers to with Alt, as its designer file holds them: <c>AccessKeys = "q"</c>. "" by default.
    /// </summary>
    public static readonly PropertyDefinition<string> AccessKeys = new("AccessKeys", PropertyCategory.Behavior, "");

    /// <summary>
    /// Whether a placed UserControl has an <see cref="Align"/>; False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> Alignable = new("Alignable", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a UserControl takes the focus itself; True by default. A placed one that does not has no <c>TabIndex</c>.
    /// </summary>
    public static readonly PropertyDefinition<bool> CanGetFocus = new("CanGetFocus", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether a placed UserControl holds the controls its form places in it; False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> ControlContainer = new("ControlContainer", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a placed UserControl has a <see cref="Default"/> and a <see cref="Cancel"/>; False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> DefaultCancel = new("DefaultCancel", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a UserControl gives the focus it is offered to the next control in the tab order; False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> ForwardFocus = new("ForwardFocus", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a placed UserControl is never shown to a running program; False by default. A placed one that is has no extent, and
    /// its class has only a <c>Left</c> and a <c>Top</c>, which a program can neither read nor set.
    /// </summary>
    public static readonly PropertyDefinition<bool> InvisibleAtRuntime = new("InvisibleAtRuntime", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a UserControl is drawn on its container's surface rather than in a window of its own; False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> Windowless = new("Windowless", PropertyCategory.Behavior);

    /// <summary>
    /// A UserControl's <c>EditAtDesignTime</c>; False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> EditAtDesignTime = new("EditAtDesignTime", PropertyCategory.Behavior);

    /// <summary>
    /// A UserControl's <c>Public</c>; False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> Public = new("Public", PropertyCategory.Misc);

    /// <summary>
    /// A UserControl's <c>HasDC</c>; True by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> HasDC = new("HasDC", PropertyCategory.Appearance, true);

    /// <summary>
    /// A UserControl's <c>ClipControls</c>; True by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> ClipControls = new("ClipControls", PropertyCategory.Appearance, true);

    /// <summary>
    /// A UserControl's <c>ClipBehavior</c>; Use Region by default.
    /// </summary>
    public static readonly PropertyDefinition<ClipBehavior> ClipBehavior = new("ClipBehavior", PropertyCategory.Appearance, Model.ClipBehavior.UseRegion);

    /// <summary>
    /// A UserControl's <c>HitBehavior</c>; Use Region by default.
    /// </summary>
    public static readonly PropertyDefinition<HitBehavior> HitBehavior = new("HitBehavior", PropertyCategory.Behavior, Model.HitBehavior.UseRegion);

    /// <summary>
    /// A UserControl's <c>DataBindingBehavior</c>; <c>vbNone</c> by default.
    /// </summary>
    public static readonly PropertyDefinition<DataBindingBehavior> DataBindingBehavior = new("DataBindingBehavior", PropertyCategory.Misc);

    /// <summary>
    /// A UserControl's <c>DataSourceBehavior</c>; <c>vbNone</c> by default.
    /// </summary>
    public static readonly PropertyDefinition<DataSourceBehavior> DataSourceBehavior = new("DataSourceBehavior", PropertyCategory.Misc);

    /// <summary>
    /// A UserControl's or a PropertyPage's <c>PaletteMode</c>. Its default is the class's.
    /// </summary>
    public static readonly PropertyDefinition<PaletteMode> PaletteMode = new("PaletteMode", PropertyCategory.Appearance);

    /// <summary>
    /// The picture whose palette a UserControl or a PropertyPage draws with where its <see cref="PaletteMode"/> is Custom, as the bytes
    /// of its image file, or <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> Palette = new("Palette", PropertyCategory.Appearance, null);

    /// <summary>
    /// A UserControl's <c>MaskPicture</c>, as the bytes of its image file, or <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> MaskPicture = new("MaskPicture", PropertyCategory.Appearance, null);

    /// <summary>
    /// The picture a designer's toolbox shows for a UserControl, as the bytes of its image file, or <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<byte[]?> ToolboxBitmap = new("ToolboxBitmap", PropertyCategory.Misc, null);

    /// <summary>
    /// A component's <c>OLEDropMode</c>; None by default.
    /// </summary>
    public static readonly PropertyDefinition<OLEDropMode> OLEDropMode = new("OLEDropMode", PropertyCategory.Behavior);

    /// <summary>
    /// How an Image shows its picture: clipped, stretched or zoomed. Where it is clipped, the Image takes its picture's size.
    /// </summary>
    public static readonly PropertyDefinition<PictureSizeMode> PictureSizeMode =
        new("PictureSizeMode", PropertyCategory.Appearance, Model.PictureSizeMode.Clip);

    /// <summary>
    /// The names a FileListBox lists: one pattern, or several separated by semicolons, such as <c>*.txt;*.bas</c>.
    /// </summary>
    public static readonly PropertyDefinition<string> Pattern = new("Pattern", PropertyCategory.Behavior, "*.*");

    /// <summary>
    /// Whether a FileListBox lists files with the archive attribute.
    /// </summary>
    public static readonly PropertyDefinition<bool> Archive = new("Archive", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether a FileListBox lists hidden files.
    /// </summary>
    public static readonly PropertyDefinition<bool> Hidden = new("Hidden", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a FileListBox lists files with no attribute.
    /// </summary>
    public static readonly PropertyDefinition<bool> Normal = new("Normal", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether a FileListBox lists read-only files, or whether a Data control opens its database for reading only, which a Data
    /// control's class defaults to False.
    /// </summary>
    public static readonly PropertyDefinition<bool> ReadOnly = new("ReadOnly", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether a FileListBox lists system files: VB's <c>System</c> property.
    /// </summary>
    public static readonly PropertyDefinition<bool> SystemFiles = new("System", PropertyCategory.Behavior);

    /// <summary>
    /// The kind of database a Data control opens, and the connection's parameters for one that is not Jet's own, such as
    /// <c>Excel 8.0;</c>.
    /// </summary>
    public static readonly PropertyDefinition<string> Connect = new("Connect", PropertyCategory.Misc, "Access");

    /// <summary>
    /// The database a Data control opens: a file, or a folder for a database of files.
    /// </summary>
    public static readonly PropertyDefinition<string> DatabaseName = new("DatabaseName", PropertyCategory.Misc, "");

    /// <summary>
    /// The table, query or SQL statement a Data control's recordset comes from.
    /// </summary>
    public static readonly PropertyDefinition<string> RecordSource = new("RecordSource", PropertyCategory.Misc, "");

    /// <summary>
    /// Whether a Data control opens its database for its program alone.
    /// </summary>
    public static readonly PropertyDefinition<bool> Exclusive = new("Exclusive", PropertyCategory.Behavior);

    /// <summary>
    /// The options a Data control opens its recordset with, a sum of DAO's <c>RecordsetOptionEnum</c> values.
    /// </summary>
    public static readonly PropertyDefinition<short> Options = new("Options", PropertyCategory.Behavior);

    /// <summary>
    /// What a Data control does when its user moves before the first record. Another value is 380.
    /// </summary>
    public static readonly PropertyDefinition<DataBOFAction> BOFAction =
        new("BOFAction", PropertyCategory.Behavior) { Valid = Enum.IsDefined };

    /// <summary>
    /// What a Data control does when its user moves past the last record. Another value is 380.
    /// </summary>
    public static readonly PropertyDefinition<DataEOFAction> EOFAction =
        new("EOFAction", PropertyCategory.Behavior) { Valid = Enum.IsDefined };

    /// <summary>
    /// The kind of recordset a Data control opens. Another value is 380.
    /// </summary>
    public static readonly PropertyDefinition<DataRecordsetType> RecordsetType =
        new("RecordsetType", PropertyCategory.Behavior, DataRecordsetType.Dynaset) { Valid = Enum.IsDefined };

    /// <summary>
    /// The database engine a Data control opens its database with. Another value is 380.
    /// </summary>
    public static readonly PropertyDefinition<DataDefaultType> DefaultType =
        new("DefaultType", PropertyCategory.Behavior, DataDefaultType.UseJet) { Valid = Enum.IsDefined };

    /// <summary>
    /// The cursor an ODBCDirect Data control opens. A program can set a value that names none, such as 3, as VB6 lets it.
    /// </summary>
    public static readonly PropertyDefinition<DataDefaultCursorType> DefaultCursorType = new("DefaultCursorType", PropertyCategory.Behavior);

    /// <summary>
    /// The <c>Negotiate</c> of a Data control, and of a placed UserControl that is <c>Alignable</c>, which the model keeps as written. A
    /// program can neither read it nor set it.
    /// </summary>
    public static readonly PropertyDefinition<bool> Negotiate = new("Negotiate", PropertyCategory.Misc) { NotAvailableAtRunTime = true };

    /// <summary>
    /// A ListBox's or ComboBox's items, in order: none by default. No two have the same name, compared without regard to case. A form's
    /// file sets them, and a program reaches them through its list members, such as <c>AddItem</c> and <see cref="Methods.Items"/>.
    /// </summary>
    public static readonly PropertyDefinition<IReadOnlyList<ListItem>> Items = new("Items", PropertyCategory.List, [])
    {
        NotAvailableAtRunTime = true,
        Valid = items => HaveUniqueNames(items, i => i.Name),
    };

    /// <summary>
    /// A StatusBar's items, in their order: none by default. No two have the same name, compared without regard to case. A form's file sets
    /// them, and a program reaches them through <see cref="Methods.StatusBarItems"/>.
    /// </summary>
    public static readonly PropertyDefinition<IReadOnlyList<StatusBarItem>> StatusBarItems = new("Items", PropertyCategory.List, [])
    {
        NotAvailableAtRunTime = true,
        Valid = items => HaveUniqueNames(items, i => i.Name) && items.All(i => i.HasValidLayout),
    };

    /// <summary>
    /// A TreeView's items that are under no other, in their order, each with the items under it: none by default. No two items of the tree have
    /// the same name, compared without regard to case. A form's file sets them, and a program reaches them through <see cref="Methods.TreeItems"/>.
    /// </summary>
    public static readonly PropertyDefinition<IReadOnlyList<TreeItem>> TreeItems = new("Items", PropertyCategory.List, ImmutableList<TreeItem>.Empty)
    {
        NotAvailableAtRunTime = true,
        Valid = items => HaveUniqueNames<TreeItem>([.. TreeItem.Everything(items).Select(i => i.Item)], i => i.Name),
        Coerce = (_, items) => items.ToImmutableList(),
    };

    /// <summary>
    /// What a TreeView puts between the texts of an item's <c>FullPath</c>: a backslash by default.
    /// </summary>
    public static readonly PropertyDefinition<string> PathSeparator = new("PathSeparator", PropertyCategory.Behavior, @"\");

    /// <summary>
    /// The milliseconds between a Timer's events. 0 stops the Timer.
    /// </summary>
    public static readonly PropertyDefinition<int> Interval = new("Interval", PropertyCategory.Behavior);

    /// <summary>
    /// The most characters a TextBox holds, from 0 to 65535, or 0 for no limit. Typing stops there, and a text set is cut to it; a
    /// text already longer stays until it is set again. In a ComboBox's edit box, typing stops there, and a text that code sets or an item chosen is
    /// whole.
    /// </summary>
    public static readonly PropertyDefinition<int> MaxLength =
        new("MaxLength", PropertyCategory.Behavior)
        {
            Valid = length => length is >= NoLimit and <= MostLength,
            Takes = new("WholeNumber", NoLimit, MostLength),
        };

    private const int NoLimit = 0, MostLength = 65535;

    /// <summary>
    /// A TextBox's or a ComboBox's <c>Value</c>: the text it holds. A TextBox with a <see cref="MaxLength"/> holds that many
    /// characters of a text set, at most. A different text selects nothing (<see cref="SelStart"/> and <see cref="SelLength"/> 0); the
    /// same text keeps the selection.
    /// </summary>
    public static readonly PropertyDefinition<string> TextValue = new("Value", PropertyCategory.Misc, "")
    {
        Coerce = CutToMaxLength,
        Assign = TextAssigned,
    };

    /// <summary>
    /// Where a TextBox's selection starts, or a ComboBox's in its edit box, or the caret's place where nothing is selected: 0 is before
    /// the first character. It takes 0 to 65535, a value past the end of the text being its end, and refuses another value (380 for a
    /// program). Setting it selects nothing.
    /// </summary>
    /// <remarks>
    /// Only a running program sets it. A ComboBox whose style is Dropdown List has no edit box, and none of its selection.
    /// </remarks>
    public static readonly PropertyDefinition<int> SelStart = new("SelStart", PropertyCategory.Misc)
    {
        RunTimeOnly = true,
        Valid = Selectable,
        Takes = new("WholeNumber", LeastSelectable, MostSelectable),
        Present = HasEditBox,
        Assign = StartAssigned,
    };

    /// <summary>
    /// The number of characters selected from <see cref="SelStart"/>. It takes 0 to 65535, a value past the end of the text selecting
    /// up to it, and refuses another value (380 for a program).
    /// </summary>
    /// <remarks>
    /// Only a running program sets it, as <see cref="SelStart"/>.
    /// </remarks>
    public static readonly PropertyDefinition<int> SelLength = new("SelLength", PropertyCategory.Misc)
    {
        RunTimeOnly = true,
        Valid = Selectable,
        Takes = new("WholeNumber", LeastSelectable, MostSelectable),
        Present = HasEditBox,
        Assign = LengthAssigned,
    };

    /// <summary>
    /// The selected text, "" where nothing is selected. Setting it puts the text in place of the selection, or at the caret, and
    /// leaves the caret after it with nothing selected: it sets the control's <see cref="TextValue"/>, <see cref="SelStart"/> and
    /// <see cref="SelLength"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Where a TextBox has a <see cref="MaxLength"/>, what does not fit is left out. A box that is not multi-line takes the text in
    /// one step, even where its text does not change, and in none where nothing is selected and a text other than "" does not fit at
    /// all. A multi-line box takes it in two steps: the selection is deleted, where there is one, then the text is inserted, where
    /// some of it fits. A view raises a Changed for each step.
    /// </para>
    /// <para>
    /// Only a running program sets it, as <see cref="SelStart"/>. A <see langword="null"/> text is refused with an
    /// <see cref="ArgumentNullException"/>.
    /// </para>
    /// </remarks>
    public static readonly PropertyDefinition<string> SelText = new("SelText", PropertyCategory.Misc, "")
    {
        RunTimeOnly = true,
        Present = HasEditBox,
        Read = Selected,
        Assign = Replacing,
    };

    /// <summary>
    /// Whether a TextBox holds more than one line. A multi-line box takes Enter as a new line, where its <see cref="EnterKeyBehavior"/> is
    /// True, and wraps its lines, where its <see cref="WordWrap"/> is True and it has no horizontal scroll bar.
    /// </summary>
    public static readonly PropertyDefinition<bool> MultiLine = new("MultiLine", PropertyCategory.Behavior) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Whether Enter stays in a TextBox, the default: a <see cref="MultiLine"/> box takes it as a new line, and another box types nothing.
    /// Where it is False, Enter moves the focus to the next control in the tab order, as Tab does, whatever <see cref="MultiLine"/> is, and
    /// Ctrl+Enter types a multi-line box's new line.
    /// </summary>
    public static readonly PropertyDefinition<bool> EnterKeyBehavior = new("EnterKeyBehavior", PropertyCategory.Behavior, true);

    /// <summary>
    /// What the characters typed in a ListBox or a ComboBox are matched with. A ListBox's is <see cref="Model.MatchEntry.FirstLetter"/> by
    /// default, and a ComboBox's <see cref="Model.MatchEntry.Complete"/>.
    /// </summary>
    public static readonly PropertyDefinition<MatchEntry> MatchEntry = new("MatchEntry", PropertyCategory.Behavior, Model.MatchEntry.FirstLetter)
    {
        Valid = static match => Enum.IsDefined(match),
    };

    /// <summary>
    /// The most rows a ComboBox's list shows as it opens, 8 by default: a list with more items scrolls. It takes 0 or more, and refuses
    /// another value (380 for a program); 0 shows as many rows as the default. It has no effect on a Simple Combo, whose list takes the rest of its height.
    /// </summary>
    public static readonly PropertyDefinition<int> ListRows = new("ListRows", PropertyCategory.Behavior, 8)
    {
        Valid = static rows => rows >= LeastRows,
        Takes = new("WholeNumber", LeastRows, int.MaxValue),
    };

    private const int LeastRows = 0;

    /// <summary>
    /// A TextBox's scroll bars. A box that is not multi-line has none.
    /// </summary>
    public static readonly PropertyDefinition<ScrollBars> ScrollBars =
        new("ScrollBars", PropertyCategory.Appearance, Model.ScrollBars.None) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// The character a TextBox shows for each character of its text, or "" to show its text. One character at most.
    /// </summary>
    public static readonly PropertyDefinition<string> PasswordChar =
        new("PasswordChar", PropertyCategory.Behavior, "") { Valid = character => character.Length <= 1, Takes = new("OneCharacter") };

    /// <summary>
    /// The border inside a form's client area, MSForms' <c>BorderStyle</c> of a UserForm: the form reads it back, and draws none. A form's
    /// <c>BorderStyle</c> in VB6 is its window's frame.
    /// </summary>
    public static readonly PropertyDefinition<BorderStyle> InsideBorderStyle = new("InsideBorderStyle", PropertyCategory.Appearance);

    /// <summary>
    /// Whether the control's background is drawn, in its <see cref="BackColor"/>. A Shape and an Image draw none by default, and a control with
    /// a caption or a text draws its own.
    /// </summary>
    public static readonly PropertyDefinition<BackStyle> BackStyle = new("BackStyle", PropertyCategory.Appearance, Model.BackStyle.Transparent);

    /// <summary>
    /// The colour of a Line, or of a Shape's border, or of a control's border that is a single line: one whose <see cref="Appearance"/> is Flat. A
    /// three-dimensional border keeps the system's colours. A form reads it back, and draws nothing with it.
    /// </summary>
    public static readonly PropertyDefinition<FormColor> BorderColor = new("BorderColor", PropertyCategory.Appearance, FormColor.Black);

    /// <summary>
    /// How a Shape's border or a Line is drawn: VB's <c>BorderStyle</c> of the two.
    /// </summary>
    public static readonly PropertyDefinition<LineStyle> LineStyle = new("LineStyle", PropertyCategory.Appearance, Model.LineStyle.Solid);

    /// <summary>
    /// The colour a figure is filled with.
    /// </summary>
    public static readonly PropertyDefinition<FormColor> FillColor = new("FillColor", PropertyCategory.Appearance, FormColor.Black);

    /// <summary>
    /// How a figure is filled.
    /// </summary>
    public static readonly PropertyDefinition<FillStyle> FillStyle = new("FillStyle", PropertyCategory.Appearance, Model.FillStyle.Transparent);

    /// <summary>
    /// The figure a Shape draws.
    /// </summary>
    public static readonly PropertyDefinition<ShapeType> Shape = new("Shape", PropertyCategory.Appearance);

    /// <summary>
    /// The horizontal coordinate of a Line's first end, in its container's scale.
    /// </summary>
    public static readonly PropertyDefinition<double> X1 = new("X1", PropertyCategory.Position);

    /// <summary>
    /// The vertical coordinate of a Line's first end, in its container's scale.
    /// </summary>
    public static readonly PropertyDefinition<double> Y1 = new("Y1", PropertyCategory.Position);

    /// <summary>
    /// The horizontal coordinate of a Line's second end, in its container's scale.
    /// </summary>
    public static readonly PropertyDefinition<double> X2 = new("X2", PropertyCategory.Position);

    /// <summary>
    /// The vertical coordinate of a Line's second end, in its container's scale.
    /// </summary>
    public static readonly PropertyDefinition<double> Y2 = new("Y2", PropertyCategory.Position);

    /// <summary>
    /// How a Line's colour, or the colour of a form's or a PictureBox's drawing, combines with what is drawn under it: a raster
    /// operation from 1 to 16, GDI's of the same number. 13, the default, draws the colour as it is. Another value is refused (380 for
    /// a program).
    /// </summary>
    public static readonly PropertyDefinition<short> DrawMode =
        new("DrawMode", PropertyCategory.Appearance, 13)
        {
            Valid = mode => mode is >= LeastDrawMode and <= MostDrawMode,
            Takes = new("WholeNumber", LeastDrawMode, MostDrawMode),
        };

    private const short LeastDrawMode = 1, MostDrawMode = 16;

    /// <summary>
    /// How much a scroll bar's value changes when the user clicks its track.
    /// </summary>
    public static readonly PropertyDefinition<short> LargeChange = new("LargeChange", PropertyCategory.Behavior, 1);

    /// <summary>
    /// How much a scroll bar's value changes when the user clicks one of its arrows.
    /// </summary>
    public static readonly PropertyDefinition<short> SmallChange = new("SmallChange", PropertyCategory.Behavior, 1);

    /// <summary>
    /// A scroll bar's value at its left or top end.
    /// </summary>
    public static readonly PropertyDefinition<short> Min = new("Min", PropertyCategory.Behavior);

    /// <summary>
    /// A scroll bar's value at its right or bottom end.
    /// </summary>
    public static readonly PropertyDefinition<short> Max = new("Max", PropertyCategory.Behavior, 32767);

    /// <summary>
    /// A scroll bar's value, from <see cref="Min"/> to <see cref="Max"/>.
    /// </summary>
    public static readonly PropertyDefinition<short> ScrollBarValue = new("Value", PropertyCategory.Misc);

    /// <summary>
    /// Whether an OptionButton is the selected one of its group, a Boolean to a program.
    /// </summary>
    public static readonly PropertyDefinition<bool> OptionButtonValue = new("Value", PropertyCategory.Misc);

    /// <summary>
    /// The group an OptionButton is in among the option buttons of its container: the ones with the same name are a group, and selecting
    /// one clears the others. The ones with no name, the default, are a group too. A name in two containers is two groups. Names
    /// compare without regard to case, as every name does.
    /// </summary>
    public static readonly PropertyDefinition<string> GroupName = new("GroupName", PropertyCategory.Misc, "");

    /// <summary>
    /// A CommandButton's Value, a Boolean to a program. Setting it to True clicks the button, which raises its Click with the Value
    /// True, and the Value is False again once Click returns. False does nothing. A form's file holds no Value.
    /// </summary>
    public static readonly PropertyDefinition<bool> CommandButtonValue = new("Value", PropertyCategory.Misc);

    /// <summary>
    /// Whether the user is prevented from changing the control's value, which code still changes. The control keeps its look, takes the focus and
    /// raises its mouse and key events. A CommandButton has no value to change: its <c>Locked</c> reads back what it was given, and has no effect.
    /// </summary>
    public static readonly PropertyDefinition<bool> Locked = new("Locked", PropertyCategory.Behavior);

    /// <summary>
    /// Whether the focus moves to the next control, as with the Tab key, as the user types the last character that <see cref="MaxLength"/> allows.
    /// </summary>
    public static readonly PropertyDefinition<bool> AutoTab = new("AutoTab", PropertyCategory.Behavior);

    /// <summary>
    /// Whether the Tab key types a tab in a TextBox that is <see cref="MultiLine"/>. False, the default, moves the focus to the next control, as
    /// it does in a single-line box either way. Shift and Tab move the focus back.
    /// </summary>
    public static readonly PropertyDefinition<bool> TabKeyBehavior = new("TabKeyBehavior", PropertyCategory.Behavior);

    /// <summary>
    /// Whether the focus stays in a ComboBox while none of its items has its text, which is not "": its <c>MatchFound</c> is False. The focus still goes to
    /// a control whose <see cref="CausesValidation"/> is False, such as a Cancel button.
    /// </summary>
    public static readonly PropertyDefinition<bool> MatchRequired = new("MatchRequired", PropertyCategory.Behavior);

    /// <summary>
    /// The width of a ComboBox's open list, in pixels, or 0, the default, for the combo's own. A Simple Combo's list is as wide as the combo.
    /// </summary>
    public static readonly PropertyDefinition<double> ListWidth = new("ListWidth", PropertyCategory.Behavior) { Valid = width => double.IsFinite(width) && width >= 0 };

    /// <summary>
    /// Whether a click on a CommandButton moves the focus to it, as it does by default. Where it is False, the control that has the focus keeps it,
    /// and raises no Validate for the click; the Tab key and <c>SetFocus</c> still give the button the focus.
    /// </summary>
    public static readonly PropertyDefinition<bool> TakeFocusOnClick = new("TakeFocusOnClick", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether a ListBox selects more than one item, and how.
    /// </summary>
    public static readonly PropertyDefinition<SelectionMode> SelectionMode =
        new("SelectionMode", PropertyCategory.Behavior, Model.SelectionMode.Single) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Whether a ListBox shows a check box before each item, which is checked where the item is selected.
    /// </summary>
    public static readonly PropertyDefinition<bool> CheckBoxes = new("CheckBoxes", PropertyCategory.Appearance) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// How a ComboBox is drawn and behaves.
    /// </summary>
    public static readonly PropertyDefinition<DropDownStyle> DropDownStyle =
        new("DropDownStyle", PropertyCategory.Behavior, Model.DropDownStyle.DropdownCombo) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Whether a ListBox's or a Simple Combo's height is snapped to whole rows of its list. True by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> IntegralHeight = new("IntegralHeight", PropertyCategory.Behavior, true) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Whether a ListBox or a ComboBox keeps its items sorted by their text: an <c>AddItem</c> given no index puts its item where
    /// <see cref="ListOrder.IndexOf"/> says, and the items of the form's file are sorted as the form is shown. False by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> Sorted = new("Sorted", PropertyCategory.Behavior, false) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// The side a CheckBox's or an OptionButton's box is on: VB's <c>Alignment</c> of the two. A Graphical one has no box.
    /// </summary>
    public static readonly PropertyDefinition<CheckAlign> CheckAlign = new("CheckAlign", PropertyCategory.Appearance, Model.CheckAlign.Left)
    {
        Valid = Enum.IsDefined,
    };

    /// <summary>
    /// How a CommandButton, CheckBox or OptionButton is drawn.
    /// </summary>
    public static readonly PropertyDefinition<ButtonStyle> ButtonStyle =
        new("ButtonStyle", PropertyCategory.Appearance, Model.ButtonStyle.Standard) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Where a form opens on the screen.
    /// </summary>
    public static readonly PropertyDefinition<StartUpPosition> StartUpPosition =
        new("StartUpPosition", PropertyCategory.Position, Model.StartUpPosition.Manual) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Whether a form's window is minimised or maximised. In a form's file, it is the state the form opens in. A program reads and assigns it
    /// through the window (<see cref="Methods.WindowState"/>), which answers <see cref="Model.WindowState.Normal"/> until the form is shown.
    /// </summary>
    public static readonly PropertyDefinition<WindowState> WindowState =
        new("WindowState", PropertyCategory.Position, Model.WindowState.Normal) { Valid = Enum.IsDefined };

    /// <summary>
    /// Whether a form has a button on the task bar.
    /// </summary>
    public static readonly PropertyDefinition<bool> ShowInTaskbar = new("ShowInTaskbar", PropertyCategory.Misc, true) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// The control's position in its form's tab order.
    /// </summary>
    public static readonly PropertyDefinition<short> TabIndex = new("TabIndex", PropertyCategory.Behavior);

    /// <summary>
    /// Whether the Tab key moves the focus to the control.
    /// </summary>
    public static readonly PropertyDefinition<bool> TabStop = new("TabStop", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether Enter clicks the CommandButton from any control of its form but another CommandButton or a combo's open list: the form's default
    /// button. A form in the format 2026.1 does not have it, and names the button in <see cref="DefaultButtonName"/>.
    /// </summary>
    public static readonly PropertyDefinition<bool> Default = new("Default", PropertyCategory.Behavior);

    /// <summary>
    /// Whether Esc clicks the CommandButton from any control of its form but a combo's open list: the form's cancel button. A form in the
    /// format 2026.1 does not have it, and names the button in <see cref="CancelButtonName"/>.
    /// </summary>
    public static readonly PropertyDefinition<bool> Cancel = new("Cancel", PropertyCategory.Behavior);

    /// <summary>
    /// The name of the form's default button, which Enter clicks: a CommandButton, or a placed UserControl whose <see cref="DefaultCancel"/> is
    /// True. An element of a control array is named with its index, as in <c>cmdSave(1)</c>. Empty for no default button.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A program that assigns a name no button of the form has gets error 380, Invalid property value.
    /// </para>
    /// <para>
    /// On a form in the former format that doesn't set it, it reads the name of the first CommandButton whose <see cref="Default"/> is True.
    /// A VB6 form that is not ported has only <see cref="Default"/>.
    /// </para>
    /// <para>
    /// <b>Not implemented.</b> Enter and Esc raise nothing on a placed UserControl that is named.
    /// </para>
    /// </remarks>
    public static readonly PropertyDefinition<string> DefaultButtonName = ButtonName("DefaultButtonName", Default);

    /// <summary>
    /// The name of the form's cancel button, which Esc clicks: as <see cref="DefaultButtonName"/> names the default one, with
    /// <see cref="Cancel"/> in the former format.
    /// </summary>
    public static readonly PropertyDefinition<string> CancelButtonName = ButtonName("CancelButtonName", Cancel);

    // The flag is what a form in the former format says where it names no button.
    private static PropertyDefinition<string> ButtonName(string name, PropertyDefinition<bool> flag)
    {
        PropertyDefinition<string>? property = null;
        property = new PropertyDefinition<string>(name, PropertyCategory.Behavior, "")
        {
            Read = form => form.IsSet(property!) || form.Format == FormFormat.V2026_1 ? form.Stored(property!) : DialogButtons.Flagged(form, flag),
            ValidOn = (form, value) => value.Length == 0 || DialogButtons.Named(form, value) is not null,
        };
        return property;
    }

    /// <summary>
    /// Whether a form receives keyboard events before the control that has the focus.
    /// </summary>
    public static readonly PropertyDefinition<bool> KeyPreview = new("KeyPreview", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a form's title bar has a Maximize button.
    /// </summary>
    public static readonly PropertyDefinition<bool> MaxButton = new("MaxButton", PropertyCategory.Appearance, true) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Whether a form's title bar has a Minimize button.
    /// </summary>
    public static readonly PropertyDefinition<bool> MinButton = new("MinButton", PropertyCategory.Appearance, true) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// Whether a menu item shows a check mark.
    /// </summary>
    public static readonly PropertyDefinition<bool> Checked = new("Checked", PropertyCategory.Appearance);

    /// <summary>
    /// Whether a menu lists the open child windows of a multiple-document interface form.
    /// </summary>
    public static readonly PropertyDefinition<bool> WindowList = new("WindowList", PropertyCategory.Misc) { ReadOnlyAtRunTime = true };

    /// <summary>
    /// The key that chooses a menu item from anywhere on its form, or <see langword="null"/> for none.
    /// </summary>
    public static readonly PropertyDefinition<MenuShortcut?> Shortcut = new("Shortcut", PropertyCategory.Misc) { NotAvailableAtRunTime = true };

    /// <summary>
    /// Where a top-level menu goes on its form's menu bar while an object of an OLE container is active. A program can neither read
    /// nor set it.
    /// </summary>
    public static readonly PropertyDefinition<NegotiatePosition> NegotiatePosition = new("NegotiatePosition", PropertyCategory.Misc)
    {
        NotAvailableAtRunTime = true,
    };

    /// <summary>
    /// Whether choosing a menu item ticks or unticks it before its Click: an RD-VBA addition. False, the default, leaves
    /// <c>Checked</c> to the program, as a VB6 menu does.
    /// </summary>
    public static readonly PropertyDefinition<bool> CheckOnClick = new("CheckOnClick", PropertyCategory.Behavior);

    /// <summary>
    /// The name of the form's menu whose items pop up as the user releases the right mouse button over the component: an RD-VBA
    /// addition. The name is compared without regard to case. An empty name, the default, or one that names none of the form's menus
    /// pops up none.
    /// </summary>
    public static readonly PropertyDefinition<string> ContextMenu = new("ContextMenu", PropertyCategory.Behavior, "");

    /// <summary>
    /// Whether a click can give a CheckBox or a ToggleButton the value Null. True makes a click go from False to True, from True to Null, and from
    /// Null to False. False, the default, makes a click switch between False and True, and a ToggleButton is Null only where code or
    /// the form's file makes it so.
    /// </summary>
    public static readonly PropertyDefinition<bool> TripleState = new("TripleState", PropertyCategory.Behavior);

    /// <summary>
    /// Whether a CheckBox is checked or a ToggleButton is down: True, False, the default, or <see langword="null"/> where it is Null,
    /// neither. A Boolean or a Null to a program.
    /// </summary>
    public static readonly PropertyDefinition<bool?> TriStateValue = new("Value", PropertyCategory.Misc, false);

    /// <summary>
    /// A SpinButton's value, a Long to a program. Its arrows move it by <see cref="SpinButtonSmallChange"/>, from
    /// <see cref="SpinButtonMin"/> to <see cref="SpinButtonMax"/>.
    /// </summary>
    public static readonly PropertyDefinition<int> SpinButtonValue = new("Value", PropertyCategory.Misc);

    /// <summary>
    /// The value a SpinButton's down or left arrow moves its value toward, a Long to a program; 0 by default.
    /// </summary>
    public static readonly PropertyDefinition<int> SpinButtonMin = new("Min", PropertyCategory.Behavior);

    /// <summary>
    /// The value a SpinButton's up or right arrow moves its value toward, a Long to a program; 100 by default.
    /// </summary>
    public static readonly PropertyDefinition<int> SpinButtonMax = new("Max", PropertyCategory.Behavior, 100);

    /// <summary>
    /// How much a click on one of a SpinButton's arrows changes its value, a Long to a program; 1 by default.
    /// </summary>
    public static readonly PropertyDefinition<int> SpinButtonSmallChange = new("SmallChange", PropertyCategory.Behavior, 1);

    /// <summary>
    /// A ProgressBar's value, a Double to a program; 0 by default. A program sets it from <see cref="ProgressBarMin"/> to
    /// <see cref="ProgressBarMax"/>, both included, or between them where the first is the greater: another value is refused (380 for a program).
    /// </summary>
    public static readonly PropertyDefinition<double> ProgressBarValue =
        new("Value", PropertyCategory.Misc) { Valid = double.IsFinite, ValidOn = IsInTheRange };

    /// <summary>
    /// A ProgressBar's value where it is empty, a Double to a program; 0 by default. Setting it leaves <see cref="ProgressBarValue"/> as it
    /// is.
    /// </summary>
    public static readonly PropertyDefinition<double> ProgressBarMin = new("Min", PropertyCategory.Behavior) { Valid = double.IsFinite };

    /// <summary>
    /// A ProgressBar's value where it is full, a Double to a program; 100 by default. Setting it leaves <see cref="ProgressBarValue"/> as it
    /// is.
    /// </summary>
    public static readonly PropertyDefinition<double> ProgressBarMax = new("Max", PropertyCategory.Behavior, 100) { Valid = double.IsFinite };

    private static bool IsInTheRange(ComponentInstance bar, double value)
    {
        var (min, max) = (bar.Get(ProgressBarMin), bar.Get(ProgressBarMax));
        return value >= Math.Min(min, max) && value <= Math.Max(min, max);
    }

    /// <summary>
    /// Whether a ScrollBar, a ProgressBar or a SpinButton is vertical or horizontal. Auto, the default, follows the control's shape: horizontal
    /// where it is wider than it is tall.
    /// </summary>
    public static readonly PropertyDefinition<ControlOrientation> Orientation =
        new("Orientation", PropertyCategory.Appearance, ControlOrientation.Auto);

    /// <summary>
    /// The milliseconds between the repeated moves of a SpinButton's value while one of its arrows is held down; 50 by default. The
    /// first move comes as the arrow is pressed, and the second five times the delay later.
    /// </summary>
    public static readonly PropertyDefinition<int> Delay = new("Delay", PropertyCategory.Behavior, 50)
    {
        Valid = delay => delay >= LeastDelay,
        Takes = new("WholeNumberAtLeast", LeastDelay),
    };

    private const int LeastDelay = 0;

    /// <summary>
    /// The scroll bars a form or a Frame shows, named <c>ScrollBars</c>: none by default. A bar shows where its direction has more
    /// to scroll than the inside shows, and always where <see cref="KeepScrollBarsVisible"/> keeps it.
    /// </summary>
    public static readonly PropertyDefinition<ScrollBars> ContainerScrollBars =
        new("ScrollBars", PropertyCategory.Appearance, Model.ScrollBars.None);

    /// <summary>
    /// The scroll bars of <see cref="ContainerScrollBars"/> a form or a Frame shows even with nothing to scroll: both by default.
    /// </summary>
    public static readonly PropertyDefinition<ScrollBars> KeepScrollBarsVisible =
        new("KeepScrollBarsVisible", PropertyCategory.Appearance, Model.ScrollBars.Both);

    /// <summary>
    /// The height of the area a form or a Frame scrolls, in pixels. At 0, the default, or at no more than the inside's height, it
    /// has nothing to scroll down.
    /// </summary>
    public static readonly PropertyDefinition<double> ScrollHeight = new("ScrollHeight", PropertyCategory.Position);

    /// <summary>
    /// The width of the area a form or a Frame scrolls, in pixels. At 0, the default, or at no more than the inside's width, it has
    /// nothing to scroll across.
    /// </summary>
    public static readonly PropertyDefinition<double> ScrollWidth = new("ScrollWidth", PropertyCategory.Position);

    /// <summary>
    /// How far a form or a Frame is scrolled across, in pixels: the left edge of the area it shows. Setting it scrolls the view, no
    /// further than the area's end, and raises <see cref="Events.ViewScroll"/> where the view moves; the user's scroll sets it.
    /// </summary>
    public static readonly PropertyDefinition<double> ScrollLeft = new("ScrollLeft", PropertyCategory.Position);

    /// <summary>
    /// How far a form or a Frame is scrolled down, in pixels: the top edge of the area it shows. Setting it scrolls the view, no
    /// further than the area's end, and raises <see cref="Events.ViewScroll"/> where the view moves; the user's scroll sets it.
    /// </summary>
    public static readonly PropertyDefinition<double> ScrollTop = new("ScrollTop", PropertyCategory.Position);

    /// <summary>
    /// The data source the control's value is bound to, as an MSForms form names it, such as a worksheet cell (<c>Sheet1!A1</c>). It is
    /// kept as text and binds nothing: nothing resolves it. Empty by default.
    /// </summary>
    public static readonly PropertyDefinition<string> ControlSource = new("ControlSource", PropertyCategory.Misc, "");

    /// <summary>
    /// The data source a list's items come from, as an MSForms form names it, such as a worksheet range (<c>Sheet1!A1:A10</c>). It is
    /// kept as text and fills nothing: nothing resolves it. Empty by default.
    /// </summary>
    public static readonly PropertyDefinition<string> RowSource = new("RowSource", PropertyCategory.Misc, "");

    /// <summary>
    /// Whether a MultiPage's or a TabStrip's tabs wrap onto more rows when they do not fit in one. When they do not, the tabs that do
    /// not fit are cut off.
    /// </summary>
    public static readonly PropertyDefinition<bool> MultiRow = new("MultiRow", PropertyCategory.Appearance);

    /// <summary>
    /// How a MultiPage or a TabStrip shows its tabs: as tabs, the default, as buttons, or not at all. MSForms' <c>Style</c>.
    /// </summary>
    public static readonly PropertyDefinition<TabStyle> TabStyle = new("TabStyle", PropertyCategory.Appearance, Model.TabStyle.Tabs)
    {
        Valid = Enum.IsDefined,
    };

    /// <summary>
    /// Which side of a MultiPage or a TabStrip its tabs are on, the top by default.
    /// </summary>
    public static readonly PropertyDefinition<TabOrientation> TabOrientation =
        new("TabOrientation", PropertyCategory.Appearance, Model.TabOrientation.Top) { Valid = Enum.IsDefined };

    /// <summary>
    /// The width of every tab of a MultiPage or a TabStrip, in DIP; 0, the default, sizes each tab to its caption.
    /// </summary>
    public static readonly PropertyDefinition<double> TabFixedWidth = new("TabFixedWidth", PropertyCategory.Appearance)
    {
        Valid = w => w >= LeastTabSize,
        Takes = new("NumberAtLeast", LeastTabSize),
    };

    /// <summary>
    /// The height of every tab of a MultiPage or a TabStrip, in DIP; 0, the default, sizes the tabs to their captions' font.
    /// </summary>
    public static readonly PropertyDefinition<double> TabFixedHeight = new("TabFixedHeight", PropertyCategory.Appearance)
    {
        Valid = h => h >= LeastTabSize,
        Takes = new("NumberAtLeast", LeastTabSize),
    };

    private const double LeastTabSize = 0;

    /// <summary>
    /// The index of a MultiPage's selected page, or of a TabStrip's selected tab, from 0; -1 when it has none. Setting it selects that
    /// page or tab. MSForms' <c>Value</c>. As in MSForms, a program can set it to -1, or to the index of one of the control's pages or
    /// tabs; any other value is error 380, and the selection stays.
    /// </summary>
    public static readonly PropertyDefinition<int> SelectedIndex = new("SelectedIndex", PropertyCategory.Behavior)
    {
        Valid = i => i >= NoSelectedIndex,
        Takes = new("WholeNumberAtLeast", NoSelectedIndex),
        ValidOn = (component, i) => i < SelectedIndexes.Count(component),
    };

    private const int NoSelectedIndex = -1;

    /// <summary>
    /// A TabStrip's tabs, in their order: two, <c>Tab1</c> and <c>Tab2</c>, by default. No two have the same name, compared without
    /// regard to case. A program changes them through <see cref="Model.Tabs"/>.
    /// </summary>
    public static readonly PropertyDefinition<IReadOnlyList<Tab>> Tabs = new("Tabs", PropertyCategory.List, [new("Tab1", "Tab1"), new("Tab2", "Tab2")])
    {
        Valid = tabs => tabs.All(t => t is not null)
                        && tabs.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == tabs.Count,
    };

    /// <summary>
    /// An ImageList's pictures, in their order: none by default. No two have the same name, compared without regard to case. A form's file
    /// sets them, and a program reaches them through <see cref="Methods.ListImages"/>.
    /// </summary>
    public static readonly PropertyDefinition<IReadOnlyList<ListImage>> ListImages = new("ListImages", PropertyCategory.List, [])
    {
        NotAvailableAtRunTime = true,
        Valid = images => HaveUniqueNames(images, i => i.Name),
    };

    /// <summary>
    /// The columns of a DataGrid, a ListBox or a ComboBox, in their order: none by default, where a DataGrid shows every column of its rows
    /// and a list the texts of its items. No two have the same name, compared without regard to case. A form's file sets them, and a
    /// program can neither read nor set them.
    /// </summary>
    public static readonly PropertyDefinition<IReadOnlyList<Column>> Columns = new("Columns", PropertyCategory.List, [])
    {
        NotAvailableAtRunTime = true,
        Valid = columns => HaveUniqueNames(columns, c => c.Name),
    };

    /// <summary>
    /// The name of the column of a ListBox or ComboBox whose cell is an item's <see cref="TextItem.Value"/>, compared without regard to case.
    /// Empty by default; a name no column has is the same as none.
    /// </summary>
    public static readonly PropertyDefinition<string> ValueMember = new("ValueMember", PropertyCategory.List, "");

    /// <summary>
    /// The name of the column of a ListBox or ComboBox whose cell is an item's <see cref="TextItem.Text"/>, compared without regard to case.
    /// Empty by default; with none, or a name no column has, it is the first column that has a <see cref="Column.Width"/>.
    /// </summary>
    public static readonly PropertyDefinition<string> DisplayMember = new("DisplayMember", PropertyCategory.List, "");

    /// <summary>
    /// Whether a DataGrid draws a line at the right edge of each of its columns.
    /// </summary>
    public static readonly PropertyDefinition<bool> GridLines = new("GridLines", PropertyCategory.Appearance);

    /// <summary>
    /// Whether a DataGrid hides the headers of its columns.
    /// </summary>
    public static readonly PropertyDefinition<bool> HideColumnHeaders = new("HideColumnHeaders", PropertyCategory.Appearance);

    /// <summary>
    /// The width of an ImageList's pictures, in pixels, as the form holds it. 0, the default, is not set.
    /// </summary>
    public static readonly PropertyDefinition<short> ImageWidth = new("ImageWidth", PropertyCategory.Appearance)
    {
        Valid = static w => w >= LeastImageSize,
        Takes = new("WholeNumber", LeastImageSize, short.MaxValue),
    };

    /// <summary>
    /// The height of an ImageList's pictures, in pixels, as the form holds it. 0, the default, is not set.
    /// </summary>
    public static readonly PropertyDefinition<short> ImageHeight = new("ImageHeight", PropertyCategory.Appearance)
    {
        Valid = static h => h >= LeastImageSize,
        Takes = new("WholeNumber", LeastImageSize, short.MaxValue),
    };

    private const short LeastImageSize = 0;

    // Whether there is no null among the items, and no two have the same name, compared without regard to case: "" is no name.
    private static bool HaveUniqueNames<T>(IReadOnlyList<T> items, Func<T, string> nameOf) where T : class =>
        items.All(item => item is not null)
        && items.Select(nameOf).Where(name => name.Length > 0).GroupBy(name => name, StringComparer.OrdinalIgnoreCase).All(same => same.Count() == 1);

    /// <summary>
    /// The types of file a CommonDialog lists: a description and its patterns for each, separated by <c>|</c>, with <c>;</c> between two
    /// patterns, such as <c>Text (*.txt)|*.txt|Pictures|*.png;*.jpg</c>. Empty, the dialog lists every file.
    /// </summary>
    public static readonly PropertyDefinition<string> Filter = new("Filter", PropertyCategory.Behavior, "");

    /// <summary>
    /// The position in <see cref="Filter"/>, from 1, of the type a CommonDialog starts with, and after a save, of the type the user chose.
    /// The dialog starts with the first type for a position <see cref="Filter"/> does not have.
    /// </summary>
    public static readonly PropertyDefinition<short> FilterIndex = new("FilterIndex", PropertyCategory.Behavior, (short)1);

    /// <summary>
    /// The file a CommonDialog starts with, and after it is accepted, the full path of the file the user chose.
    /// </summary>
    public static readonly PropertyDefinition<string> FileName = new("FileName", PropertyCategory.Behavior, "");

    /// <summary>
    /// The full path of the folder a CommonDialog starts in, where <see cref="FileName"/> gives none. Empty, the system chooses it.
    /// </summary>
    public static readonly PropertyDefinition<string> InitDir = new("InitDir", PropertyCategory.Behavior, "");

    /// <summary>
    /// The extension a CommonDialog adds to the name of a file to save that is typed without one, such as <c>txt</c>.
    /// </summary>
    public static readonly PropertyDefinition<string> DefaultExt = new("DefaultExt", PropertyCategory.Behavior, "");

    /// <summary>
    /// Whether a CommonDialog asks the user before it accepts the name of an existing file to save to. True by default.
    /// </summary>
    public static readonly PropertyDefinition<bool> OverwritePrompt = new("OverwritePrompt", PropertyCategory.Behavior, true);

    /// <summary>
    /// Whether a CommonDialog that the user cancels is error 32755. False by default: the method returns False.
    /// </summary>
    public static readonly PropertyDefinition<bool> CancelError = new("CancelError", PropertyCategory.Behavior);

    private static string CutToMaxLength(ComponentInstance component, string text) =>
        component.Class.Has(MaxLength) && !component.Class.Has(Items) && component.Get(MaxLength) is > 0 and var length && text.Length > length ? text[..length] : text;

    private static IReadOnlyList<IReadOnlyList<(PropertyDefinition, object?)>> TextAssigned(ComponentInstance component, string text) =>
        component.Class.Has(SelStart) && text != component.Get(TextValue)
            ? [[(TextValue, text), (SelStart, 0), (SelLength, 0)]]
            : [[(TextValue, text)]];

    private static IReadOnlyList<IReadOnlyList<(PropertyDefinition, object?)>> StartAssigned(ComponentInstance component, int start) =>
        [[(SelStart, Math.Min(start, component.Get(TextValue).Length)), (SelLength, 0)]];

    private static IReadOnlyList<IReadOnlyList<(PropertyDefinition, object?)>> LengthAssigned(ComponentInstance component, int length) =>
        [[(SelLength, Math.Min(length, Math.Max(0, component.Get(TextValue).Length - component.Get(SelStart))))]];

    private const int LeastSelectable = 0, MostSelectable = 65535;

    private static bool Selectable(int value) => value is >= LeastSelectable and <= MostSelectable;

    // A Dropdown List shows its item where a ComboBox of another style has its edit box.
    private static bool HasEditBox(ComponentInstance component) =>
        !component.Class.Has(DropDownStyle) || component.Get(DropDownStyle) != Model.DropDownStyle.DropdownList;

    // The selection within the text: a text a designer resets can be shorter than the selection.
    private static (int Start, int Length) Selection(ComponentInstance component, string text)
    {
        var start = Math.Min(component.Get(SelStart), text.Length);
        return (start, Math.Min(component.Get(SelLength), text.Length - start));
    }

    private static string Selected(ComponentInstance component)
    {
        var text = component.Get(TextValue);
        var (start, length) = Selection(component, text);
        return text.Substring(start, length);
    }

    // SelText's steps, each a text with the caret after what it inserts.
    private static IReadOnlyList<IReadOnlyList<(PropertyDefinition, object?)>> Replacing(ComponentInstance component, string value)
    {
        var text = component.Get(TextValue);
        var (from, count) = Selection(component, text);
        var limit = component.Class.Has(MaxLength) ? component.Get(MaxLength) : 0;
        var room = limit == 0 ? value.Length : Math.Max(0, limit - (text.Length - count));
        var inserted = value.Length > room ? value[..room] : value;
        if (!component.Class.Has(MultiLine) || !component.Get(MultiLine))
            return count > 0 || inserted.Length > 0 || value.Length == 0
                ? [Replaced(text.Remove(from, count).Insert(from, inserted), from + inserted.Length)]
                : [];
        var steps = new List<IReadOnlyList<(PropertyDefinition, object?)>>();
        if (count > 0)
            steps.Add(Replaced(text = text.Remove(from, count), from));
        if (inserted.Length > 0)
            steps.Add(Replaced(text.Insert(from, inserted), from + inserted.Length));
        return steps;
    }

    private static IReadOnlyList<(PropertyDefinition, object?)> Replaced(string text, int caret) =>
        [(TextValue, text), (SelStart, caret), (SelLength, 0)];
}
