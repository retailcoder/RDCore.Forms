// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using RDCore.Forms.Xaml;
using RDCore.SDK.Workspace.Pictures;

namespace RDCore.Forms.Model;

/// <summary>
/// The group a designer's property grid shows a property under.
/// </summary>
public enum PropertyCategory
{
    /// <summary>
    /// A property with no more specific group.
    /// </summary>
    Misc,
    /// <summary>
    /// How the component looks: its colours, font, border and caption.
    /// </summary>
    Appearance,
    /// <summary>
    /// How the component responds: whether it is enabled, takes focus, or accepts input.
    /// </summary>
    Behavior,
    /// <summary>
    /// Where the component is and how big it is.
    /// </summary>
    Position,
    /// <summary>
    /// The items a list control holds.
    /// </summary>
    List,
}

/// <summary>
/// What is said of a <see cref="PropertyCategory"/>.
/// </summary>
public static class PropertyCategories
{
    /// <summary>
    /// The category's title, in the current UI culture.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <returns>The title; empty for a value that is not a category.</returns>
    public static string Title(this PropertyCategory category) => PropertyTexts.Description($"Category.{category}");
}

/// <summary>
/// A property of a component class: its name, its value type, and its default.
/// </summary>
/// <remarks>
/// A definition is shared by every class that has the property. A class can give it a default of its own
/// (<see cref="ComponentClass.DefaultOf(PropertyDefinition)"/>): a TextBox's <c>BackColor</c> defaults to the window colour
/// where most controls default to the button face. Names compare without regard to case, as VB does.
/// </remarks>
public abstract class PropertyDefinition
{
    /// <summary>
    /// Creates a property definition.
    /// </summary>
    /// <param name="name">The property's name, as code and a designer file spell it.</param>
    /// <param name="category">The group a designer shows the property under.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or white space.</exception>
    private protected PropertyDefinition(string name, PropertyCategory category)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Category = category;
    }

    /// <summary>
    /// The property's name, as code and a designer file spell it.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The group a designer shows the property under.
    /// </summary>
    public PropertyCategory Category { get; }

    /// <summary>
    /// What the property is for, in a sentence for the person who sets it, in the current UI culture. Properties of one name have one
    /// description.
    /// </summary>
    /// <remarks>
    /// Empty for a property that only a UserControl or a property page has, and for <c>SelStart</c>, <c>SelLength</c> and
    /// <c>SelText</c>, which a designer does not show.
    /// </remarks>
    public string Description => PropertyTexts.Description(Name);

    /// <summary>
    /// The kind of editor that sets the property, which comes from <see cref="ValueType"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">No editor is named for the property's value type.</exception>
    public PropertyEditor Editor => Facts.Editor;

    /// <summary>
    /// The values to choose from, as a document writes them: the names of an enumeration's members; <c>True</c> and <c>False</c>, and
    /// <c>Null</c> where a Boolean can be Null; the names of the system colours for a colour. Empty for every other value type.
    /// </summary>
    /// <remarks>
    /// A <see cref="PropertyEditor.Choice"/> takes one of them. A <see cref="PropertyEditor.Color"/> also takes a colour a document
    /// writes as <c>#RRGGBB</c>.
    /// </remarks>
    /// <exception cref="NotSupportedException">No editor is named for the property's value type.</exception>
    public IReadOnlyList<string> Choices => Facts.Choices;

    /// <summary>
    /// Why a document cannot hold a text as the property's value, in the current UI culture: a sentence that says what to enter.
    /// </summary>
    /// <remarks>
    /// It asks of the text what the XAML reader asks of an attribute's. It does not ask what <see cref="RunTimeOnly"/> says: the
    /// reader takes no value of such a property from a document.
    /// </remarks>
    /// <param name="text">The text, as a document writes it.</param>
    /// <returns>The reason, or <see langword="null"/> where the text is a value the property can hold.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The text is refused and no editor is named for the property's value type.</exception>
    public string? RefusalOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return FormXamlValues.TryParse(ValueType, text, out var value) && Accepts(value) ? null : PropertyTexts.Refusal(Takes ?? TypeRule());
    }

    // What the property's own rule takes, where its value type does not say it.
    internal ValueRule? Takes { get; init; }

    // Whether its picture is an icon or a cursor, and no other.
    internal bool TakesIconOnly => Takes?.Key == "IconOrCursor";

    // What the value type takes. A string that has no rule of its own is never refused, so a refused line of text is a shortcut.
    private ValueRule TypeRule() => Editor switch
    {
        PropertyEditor.Number when ValueType == typeof(double) => new("Number"),
        PropertyEditor.Number when ValueType == typeof(short) => new("WholeNumber", short.MinValue, short.MaxValue),
        PropertyEditor.Number => new("WholeNumber", int.MinValue, int.MaxValue),
        PropertyEditor.Choice => new("Choice", string.Join(", ", Choices)),
        PropertyEditor.Color => new("Color"),
        PropertyEditor.Picture => new("Picture", PictureHeader.MaxBytes / (1024 * 1024)),
        PropertyEditor.Text => new("Shortcut"),
        _ => new("NotAsText"),
    };

    private ValueFacts? facts;

    private ValueFacts Facts => facts ??= ValueFacts.Of(ValueType);

    /// <summary>
    /// The CLR type of the property's values. A <see langword="null"/> value is allowed for a reference type and a nullable value type.
    /// </summary>
    public abstract Type ValueType { get; }

    /// <summary>
    /// The default value the definition declares, before any class gives it one of its own.
    /// </summary>
    public abstract object? BoxedDefault { get; }

    /// <summary>
    /// Whether a program cannot set the property, which only a designer and a form's file set. VB refuses a program's assignment
    /// with <see cref="FormError.SetNotSupportedAtRuntime"/>, and early-bound code that assigns it does not compile.
    /// </summary>
    /// <remarks>
    /// A property that is <see cref="NotAvailableAtRunTime"/> cannot be set either, and a class can make a property unavailable on its own
    /// instances: ask the class, with <see cref="ComponentClass.IsReadOnlyAtRunTime"/>.
    /// </remarks>
    public bool ReadOnlyAtRunTime { get; init; }

    /// <summary>
    /// Whether a program can neither read nor set the property, which only a designer and a form's file set. VB refuses a program's
    /// read with <see cref="FormError.GetNotSupportedAtRuntime"/> and its assignment with <see cref="FormError.SetNotSupportedAtRuntime"/>.
    /// </summary>
    /// <remarks>
    /// A class can make a property it shares with other classes unavailable on its own instances: ask the class, with
    /// <see cref="ComponentClass.IsNotAvailableAtRunTime"/> and <see cref="ComponentClass.IsReadOnlyAtRunTime"/>.
    /// </remarks>
    public bool NotAvailableAtRunTime { get; init; }

    /// <summary>
    /// Whether only a running program reads and sets the property, such as a TextBox's <c>SelStart</c>: a form's file does not hold
    /// it, and a designer does not show it.
    /// </summary>
    /// <remarks>
    /// The VB6 and XAML readers do not take it from a file, and the XAML writer leaves it out.
    /// </remarks>
    public bool RunTimeOnly { get; init; }

    // Whether a class can have the property from its container, on a form in the format 2026.1: InheritedProperties says which classes do. A read of any
    // other property never looks at a container.
    internal bool IsInheritable { get; init; }

    /// <summary>
    /// Whether <paramref name="value"/> can be held by this property: a value of <see cref="ValueType"/> that is among the
    /// property's valid values, or <see langword="null"/> where the type allows it.
    /// </summary>
    /// <param name="value">The value to test.</param>
    /// <returns><see langword="true"/> when the property can hold the value.</returns>
    /// <remarks>
    /// A program's assignment of a value the property cannot hold is VB's 380, Invalid property value.
    /// </remarks>
    public bool Accepts(object? value) =>
        value is null
            ? !ValueType.IsValueType || Nullable.GetUnderlyingType(ValueType) is not null
            : ValueType.IsInstanceOfType(value) && IsValid(value);

    // Whether a value of the property's type is among its valid values.
    private protected abstract bool IsValid(object value);

    // Whether a component can be set to a value the property accepts, where the component's other properties bound it: a MultiPage's
    // SelectedIndex is one of its pages. Reading a form's file does not check it, as the file sets it before it adds the pages.
    internal abstract bool AcceptsOn(ComponentInstance component, object? value);

    // The value a component holds when the property is set to a value.
    internal abstract object? Coerced(ComponentInstance component, object? value);

    // Whether a component has the property at all, where its other properties decide it: a Dropdown List has no edit box, and no
    // selection.
    internal abstract bool IsPresent(ComponentInstance component);

    // Whether the property's value is made from the component's other properties, and that value.
    internal abstract bool IsDerived { get; }

    internal abstract object? Derived(ComponentInstance component);

    // What a component stores when the property is set to a value, in steps: each step's values are stored together, then a
    // PropertyChanged is raised for each, in order.
    internal abstract IReadOnlyList<IReadOnlyList<(PropertyDefinition Property, object? Value)>> Assignment(
        ComponentInstance component, object? value);

    /// <summary>
    /// The property's name.
    /// </summary>
    /// <returns>The property's name.</returns>
    public override string ToString() => Name;
}

/// <summary>
/// A property of a component class whose values are of type <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The CLR type of the property's values.</typeparam>
/// <param name="name">The property's name, as code and a designer file spell it.</param>
/// <param name="category">The group a designer shows the property under.</param>
/// <param name="defaultValue">The value a component has when nothing sets the property.</param>
public sealed class PropertyDefinition<T>(string name, PropertyCategory category, T defaultValue = default!)
    : PropertyDefinition(name, category)
{
    /// <summary>
    /// The value a component has when nothing sets the property, unless its class gives the property a default of its own.
    /// </summary>
    public T Default { get; } = defaultValue;

    /// <summary>
    /// Which values of its type the property can hold, or <see langword="null"/> where it can hold all of them.
    /// </summary>
    public Func<T, bool>? Valid { get; init; }

    /// <summary>
    /// What a component holds when the property is set to a value, from the value and the component's other properties, or
    /// <see langword="null"/> for the value as set.
    /// </summary>
    public Func<ComponentInstance, T, T>? Coerce { get; init; }

    // Whether a component has the property, or null where every component of a class that has it does.
    internal Func<ComponentInstance, bool>? Present { get; init; }

    // Which valid values a component can be set to, from its other properties, or null where it can be set to all of them.
    internal Func<ComponentInstance, T, bool>? ValidOn { get; init; }

    // The value a component reads, made from its other properties, in place of a value it holds.
    internal Func<ComponentInstance, T>? Read { get; init; }

    // What a component stores when the property is set to a coerced value, in steps, in place of that value alone.
    internal Func<ComponentInstance, T, IReadOnlyList<IReadOnlyList<(PropertyDefinition Property, object? Value)>>>? Assign { get; init; }

    /// <inheritdoc/>
    public override Type ValueType => typeof(T);

    /// <inheritdoc/>
    public override object? BoxedDefault => Default;

    private protected override bool IsValid(object value) => Valid is null || Valid((T)value);

    internal override bool AcceptsOn(ComponentInstance component, object? value) => ValidOn is null || value is not T typed || ValidOn(component, typed);

    internal override object? Coerced(ComponentInstance component, object? value) =>
        Coerce is not null && value is T typed ? Coerce(component, typed) : value;

    internal override bool IsPresent(ComponentInstance component) => Present is null || Present(component);

    internal override bool IsDerived => Read is not null;

    internal override object? Derived(ComponentInstance component) => Read!(component);

    internal override IReadOnlyList<IReadOnlyList<(PropertyDefinition Property, object? Value)>> Assignment(
        ComponentInstance component, object? value)
    {
        var coerced = Coerced(component, value);
        if (Assign is null)
            return [[(this, coerced)]];
        return coerced is T typed ? Assign(component, typed) : throw new ArgumentNullException(nameof(value));
    }
}
