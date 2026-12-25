using System.Collections;

namespace RDCore.Forms.Model;

/// <summary>
/// The data a drag carries: <c>RDForms.DataObject</c>, the <c>Data</c> of a <see cref="Events.DragStart"/>, a <see cref="Events.DragOver"/> and a
/// <see cref="Events.DragDrop"/>. It holds text in formats (the text format, and custom formats a program names) and the paths of files.
/// </summary>
/// <remarks>
/// The one an event gives holds a copy of the text and paths that another program drags, or is the one the DragStart of the component dragged
/// had. A program can keep it after the drop, and can make one with
/// <c>New</c>. MSForms' <c>DataObject</c> has <c>PutInClipboard</c>, <c>GetFromClipboard</c> and <c>StartDrag</c>; RDForms' class has none of the three.
/// </remarks>
public sealed class DataObject
{
    private readonly Dictionary<string, string> texts = new(StringComparer.Ordinal);

    // The key of the text format, which no custom format's name can be: a custom format's name is never empty.
    private const string TextFormat = "";

    /// <summary>
    /// The formats the object holds text in, the text format first where it holds one: <see langword="null"/> stands for the text
    /// format, and a string for a custom format of that name.
    /// </summary>
    public IReadOnlyList<string?> Formats =>
        [.. texts.Keys.OrderBy(key => key.Length == 0 ? 0 : 1).Select(key => key.Length == 0 ? null : key)];

    /// <summary>
    /// The full paths of the files the object carries.
    /// </summary>
    public DataObjectFiles Files { get; } = new();

    /// <summary>
    /// Takes out the text of every format, and the paths of the files.
    /// </summary>
    public void Clear()
    {
        texts.Clear();
        Files.Clear();
    }

    /// <summary>
    /// Whether the object holds text in a format.
    /// </summary>
    /// <param name="format">The name of a custom format, or <see langword="null"/> for the text format.</param>
    /// <returns><see langword="true"/> where it holds text in that format.</returns>
    /// <exception cref="ArgumentException"><paramref name="format"/> is empty.</exception>
    public bool GetFormat(string? format = null) => texts.ContainsKey(KeyOf(format));

    /// <summary>
    /// The text the object holds in a format.
    /// </summary>
    /// <param name="format">The name of a custom format, or <see langword="null"/> for the text format.</param>
    /// <returns>The text, or <see langword="null"/> where the object holds none in that format.</returns>
    /// <exception cref="ArgumentException"><paramref name="format"/> is empty.</exception>
    public string? GetText(string? format = null) => texts.GetValueOrDefault(KeyOf(format));

    /// <summary>
    /// Puts text in the object in a format, in place of the text it held in that format.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="format">The name of a custom format, or <see langword="null"/> for the text format.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="format"/> is empty.</exception>
    public void SetText(string text, string? format = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        texts[KeyOf(format)] = text;
    }

    private static string KeyOf(string? format)
    {
        if (format is null)
            return TextFormat;
        ArgumentException.ThrowIfNullOrEmpty(format);
        return format;
    }
}

/// <summary>
/// The full paths of the files a <see cref="DataObject"/> carries, in the order they were added: <c>RDForms.DataObjectFiles</c>, its <c>Files</c>.
/// Nothing opens them.
/// </summary>
public sealed class DataObjectFiles : IEnumerable<string>
{
    private readonly List<string> paths = [];

    /// <summary>
    /// How many paths there are.
    /// </summary>
    public int Count => paths.Count;

    /// <summary>
    /// The path at a position, counted from 1.
    /// </summary>
    /// <param name="index">The position, from 1 to <see cref="Count"/>.</param>
    /// <returns>The path.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no path at <paramref name="index"/>.</exception>
    public string Item(int index) => paths[index - 1];

    /// <summary>
    /// Adds a path after the others.
    /// </summary>
    /// <param name="path">The full path of a file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    public void Add(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        paths.Add(path);
    }

    /// <summary>
    /// Takes out the path at a position, counted from 1.
    /// </summary>
    /// <param name="index">The position, from 1 to <see cref="Count"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no path at <paramref name="index"/>.</exception>
    public void Remove(int index) => paths.RemoveAt(index - 1);

    /// <summary>
    /// Takes out every path.
    /// </summary>
    public void Clear() => paths.Clear();

    /// <inheritdoc/>
    public IEnumerator<string> GetEnumerator() => paths.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// What a drop or a paste does with its data, which a handler can change: <c>RDForms.ReturnEffect</c>, for MSForms' <c>ReturnEffect</c>. No
/// event of RDForms gives one: the <c>Effect</c> of a <see cref="Events.DragOver"/> and a <see cref="Events.DragDrop"/> is a <see cref="DropEffect"/>.
/// </summary>
/// <param name="value">The effect the event proposes.</param>
public sealed class ReturnEffect(DropEffect value = DropEffect.None)
{
    /// <summary>
    /// The effect: the one the event proposed, or the one a handler set.
    /// </summary>
    public DropEffect Value { get; set; } = value;
}
