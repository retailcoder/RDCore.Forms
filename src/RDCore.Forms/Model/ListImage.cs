namespace RDCore.Forms.Model;

/// <summary>
/// One picture of an ImageList, which a program reaches through <see cref="ListImages"/>. Two are equal where their pictures have the same
/// bytes, whatever file each is from, and their names and tags are the same.
/// </summary>
/// <param name="Picture">
/// The bytes of the picture's file: a bitmap or an icon. None where the form's document names a file that was not read: the item then keeps its
/// place, with no picture.
/// </param>
public sealed record ListImage(byte[] Picture) : ComponentItem
{
    /// <summary>
    /// The bytes of the picture's file: a bitmap or an icon. None where the form's document names a file that was not read.
    /// </summary>
    public byte[] Picture
    {
        get;
        init
        {
            if (!ReferenceEquals(field, value))
                PicturePath = null;
            field = value;
        }
    } = Picture;

    /// <summary>
    /// The path of the file that the form's document names for the <see cref="Picture"/>, such as <c>assets/save.png</c>, as the document writes it,
    /// or <see langword="null"/> where it names none. An item given another picture has none.
    /// </summary>
    public string? PicturePath { get; internal init; }

    /// <inheritdoc/>
    public bool Equals(ListImage? other) => other is not null && base.Equals(other) && Picture.AsSpan().SequenceEqual(other.Picture);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Picture.Length);
}
