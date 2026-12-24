namespace RDCore.Forms.Model;

/// <summary>
/// One picture of an ImageList, which a program reaches through <see cref="ListImages"/>. Two are equal where their pictures have the same
/// bytes and their names and tags are the same.
/// </summary>
/// <param name="Picture">The bytes of the picture's file: a bitmap or an icon.</param>
public sealed record ListImage(byte[] Picture) : ComponentItem
{
    /// <inheritdoc/>
    public bool Equals(ListImage? other) => other is not null && base.Equals(other) && Picture.AsSpan().SequenceEqual(other.Picture);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Picture.Length);
}
