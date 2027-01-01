namespace RDCore.Forms.Model;

/// <summary>
/// One item of a StatusBar, which a program reaches through <see cref="StatusBarItems"/>. It is data, not a control, and the StatusBar raises
/// its <c>ItemClick</c>. Two are equal where every value of theirs is the same, icons compared by their bytes, whatever file each is from.
/// </summary>
public sealed record StatusBarItem : ComponentItem
{
    /// <summary>
    /// The text the item shows, as it is: a <c>&amp;</c> marks no access key.
    /// </summary>
    public string Caption { get; init; } = "";

    /// <summary>
    /// The text shown while the pointer rests on the item; the StatusBar's own where it is empty.
    /// </summary>
    public string ToolTipText { get; init; } = "";

    /// <summary>
    /// Whether a click on the item raises <c>ItemClick</c>. A disabled item is shown dimmed.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Whether the item is shown. A hidden one takes no room, and keeps its index.
    /// </summary>
    public bool Visible { get; init; } = true;

    /// <summary>
    /// The item's width in pixels, where it is neither <see cref="AutoSize"/> nor <see cref="Spring"/>: 96 by default, and never negative.
    /// </summary>
    public double Width { get; init; } = DefaultWidth;

    /// <summary>
    /// Whether the item is as wide as its text, and its icon where it has one.
    /// </summary>
    public bool AutoSize { get; init; }

    /// <summary>
    /// Whether the item shares, with the others that are <c>Spring</c>, the width the rest of the items leave.
    /// </summary>
    public bool Spring { get; init; }

    /// <summary>
    /// Which side of the item its icon and text are on: the left by default.
    /// </summary>
    public TextAlignment Alignment { get; init; }

    /// <summary>
    /// The picture shown before the item's text, as the bytes of its file, or <see langword="null"/> for none.
    /// </summary>
    public byte[]? Icon
    {
        get;
        init
        {
            if (!ReferenceEquals(field, value))
                IconPath = null;
            field = value;
        }
    }

    /// <summary>
    /// The path of the file that the form's document names for the <see cref="Icon"/>, such as <c>assets/save.png</c>, as the document writes it, or
    /// <see langword="null"/> where it names none. An item given another icon has none.
    /// </summary>
    public string? IconPath { get; internal init; }

    internal const double DefaultWidth = 96;

    internal bool HasValidLayout => Width >= 0 && double.IsFinite(Width) && Enum.IsDefined(Alignment);

    /// <inheritdoc/>
    public bool Equals(StatusBarItem? other) =>
        other is not null && base.Equals(other) && Values == other.Values
        && (Icon is null ? other.Icon is null : other.Icon is not null && Icon.AsSpan().SequenceEqual(other.Icon));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Values, Icon?.Length);

    private (string, string, bool, bool, double, bool, bool, TextAlignment) Values =>
        (Caption, ToolTipText, Enabled, Visible, Width, AutoSize, Spring, Alignment);
}
