using System.Globalization;
using RDCore.Forms.Libraries;
using RDCore.Forms.Model;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    /// <summary>
    /// The events of a control or of the form that a handler can be written for.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="control">The control; <see langword="null"/> for the form.</param>
    /// <param name="culture">The culture of the descriptions.</param>
    /// <returns>
    /// The events, by name; none for a class that raises none, such as a Shape. <see langword="null"/> where the text holds no form, or the
    /// form does not have the control, and for a panel without a name.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="document"/> or <paramref name="culture"/> is <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// An event that RDForms declares and does not raise (<see cref="EventDefinition.IsRaised"/>) is left out, as its handler never runs.
    /// </remarks>
    public static IReadOnlyList<DesignEvent>? EventsOf(string document, DesignControl? control, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (DesignDocument.Read(document, out _) is not { } read || !read.TryFind(control is null ? [] : [control], out var components, out _)
            || components[0].IsUnnamed)
            return null;

        var of = components[0].Class;
        RDFormsLibraries.Instance.TryGet(RDFormsLibraries.RDForms, out var library);
        var declared = library!.Classes.Single(each => each.Name == of.ClassName).Events.ToDictionary(each => each.Name, StringComparer.OrdinalIgnoreCase);
        // The library's texts are English, as is what a culture that RDForms has no texts for gets.
        var isDescribed = culture.TwoLetterISOLanguageName != "fr";
        return [.. of.Events.Where(each => each.IsRaised).OrderBy(each => each.Name, StringComparer.OrdinalIgnoreCase).Select(each =>
            new DesignEvent(each.Name, isDescribed ? declared[each.Name].Description : null, each == of.DefaultEvent, declared[each.Name].Parameters))];
    }
}
