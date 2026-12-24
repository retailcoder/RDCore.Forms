namespace RDCore.Forms.Model;

/// <summary>
/// The pictures of an ImageList, in their order, as a program reaches them: its <c>ListImages</c>.
/// </summary>
/// <remarks>
/// <c>Replace</c> refuses an item with a <see cref="ListImage.Picture"/> that has no bytes, or that <see cref="FormPictures.Inspect"/>
/// refuses, with error 481, Invalid picture, unless the item there has it.
/// </remarks>
public sealed class ListImages : ItemCollection<ListImage>
{
    private ListImages(ComponentInstance component)
        : base(component, Properties.ListImages, FormError.InvalidPropertyArrayIndex)
    {
    }

    /// <summary>
    /// The pictures of an ImageList.
    /// </summary>
    /// <param name="component">The ImageList.</param>
    /// <returns>Its pictures.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> is not an ImageList.</exception>
    public static ListImages Of(ComponentInstance component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return component.Class.Has(Properties.ListImages) ? new(component) : throw new ArgumentException($"{component.Name} is not an ImageList.", nameof(component));
    }

    /// <summary>
    /// Adds a picture, as the ImageList's <c>ListImages.Add</c> does.
    /// </summary>
    /// <param name="name">The item's name; <see langword="null"/> or an empty one gives it none.</param>
    /// <param name="picture">The bytes of the picture's file. An item always has a picture, so <see langword="null"/> is refused.</param>
    /// <param name="index">Where among the items to add it, from 0; <see langword="null"/> adds it last.</param>
    /// <returns>The item added.</returns>
    /// <exception cref="FormErrorException">
    /// <paramref name="picture"/> has no bytes, or <see cref="FormPictures.Inspect"/> refuses it: 481, Invalid picture.
    /// <paramref name="index"/> is below 0 or past the last item's: 381, Invalid property array index. Another item has the name, compared
    /// without regard to case: 5, Invalid procedure call or argument.
    /// </exception>
    public ListImage Add(string? name = null, byte[]? picture = null, int? index = null) =>
        Insert(new ListImage(PictureOf(picture, null)) { Name = name ?? "" }, index);

    /// <summary>
    /// Removes the item at an index, as the ImageList's <c>ListImages.Remove</c> does.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <exception cref="FormErrorException">No item has the index: 381, Invalid property array index.</exception>
    public void Remove(int index) => RemoveAt(index);

    /// <summary>
    /// Removes the item of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <exception cref="FormErrorException">No item has the name: 381, Invalid property array index.</exception>
    public void Remove(string name) => RemoveAt(IndexOf(name));

    /// <summary>
    /// Removes every item, as the ImageList's <c>ListImages.Clear</c> does.
    /// </summary>
    public void Clear() => Component.Set(Properties.ListImages, []);

    private protected override ListImage Checked(ListImage item, ListImage current) =>
        item with { Picture = PictureOf(item.Picture, current.Picture) };

    // An item's picture is checked as an icon is, but there is always one.
    private static byte[] PictureOf(byte[]? given, byte[]? current) =>
        FormPictures.IconOf(given, current) ?? throw new FormErrorException(FormError.InvalidPicture);
}
