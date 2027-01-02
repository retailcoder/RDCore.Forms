// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using System.Text;
using RDCore.SDK.Runtime;

namespace RDCore.Forms.Model;

/// <summary>
/// A component of a form as its designer holds it: a form's root, a control or a menu item, with the properties set on it and the
/// components it contains.
/// </summary>
/// <remarks>
/// A property that is not set has its class's default (<see cref="ComponentClass.DefaultOf(PropertyDefinition)"/>), but for a size on a form in the
/// format 2026.1 (<see cref="FormFormat.V2026_1"/>), which has the class's usual one, and for a control's font, colours and <c>RightToLeft</c> on such a
/// form, which are its container's. Containment is kept in both directions, by
/// <see cref="SetContainer"/> only, so <see cref="Container"/> and <see cref="Contents"/> always agree.
/// </remarks>
public sealed class ComponentInstance
{
    private readonly Dictionary<PropertyDefinition, object?> values = [];
    private readonly List<ComponentInstance> contents = [];
    private string name;

    /// <summary>
    /// Creates an instance of <paramref name="componentClass"/>, with no property set and no container.
    /// </summary>
    /// <param name="componentClass">The instance's class.</param>
    /// <param name="name">The instance's name.</param>
    /// <param name="index">The instance's index in its control array, or <see langword="null"/> when it is not in one.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or white space.</exception>
    public ComponentInstance(ComponentClass componentClass, string name, int? index = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Class = componentClass;
        this.name = name;
        Index = index;
    }

    private ComponentInstance(ComponentClass panel)
    {
        Class = panel;
        name = "";
        IsUnnamed = true;
    }

    // A panel without a name: it arranges what is in it, and is in the layout of its form alone. See Arranged.
    internal static ComponentInstance Unnamed(ComponentClass panel) => new(panel);

    /// <summary>
    /// What a component's <see cref="Name"/> is for, in the current UI culture: a designer shows it with the properties.
    /// </summary>
    public static string NameDescription => PropertyTexts.Description("Component.Name");

    /// <summary>
    /// What a component's <see cref="Index"/> is for, in the current UI culture: a designer shows it with the properties.
    /// </summary>
    public static string IndexDescription => PropertyTexts.Description("Component.Index");

    /// <summary>
    /// Raised after a property is set or reset, whether or not its value differs, and after a value the component has from its container
    /// changes.
    /// </summary>
    public event EventHandler<ComponentPropertyChangedEventArgs>? PropertyChanged;

    // What handles PropertyChanged: whoever holds this component keeps it alive.
    internal IEnumerable<object> Followers => PropertyChanged?.GetInvocationList().Select(handler => handler.Target).OfType<object>() ?? [];

    /// <summary>
    /// The instance's class.
    /// </summary>
    public ComponentClass Class { get; }

    /// <summary>
    /// The instance's name, as code refers to it. Every element of a control array has the array's name.
    /// </summary>
    /// <exception cref="ArgumentException">The name set is empty or white space.</exception>
    public string Name
    {
        get => name;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            name = value;
        }
    }

    // A program's rename of a control it added, which takes any name, an empty one too (FormDefinition.RenameControl).
    internal void Rename(string newName) => name = newName;

    // Whether the Changed being raised is a selection's: the selected item of a list or a tab control moved, or left with a list's items.
    // VB6 raises a choice's Click alone, and nothing for RemoveItem or Clear, so a VB6 form that is not ported hears such a Changed as
    // no Change (FormsPortMap.LegacyNameOf). RDCore.Forms.Avalonia's controls set it for the Changed they raise.
    internal bool ChangedBySelection { get; set; }

    // Whether the Click being raised is a list's for a RemoveItem of its selected item. VB6 raises none, so a VB6 form that is not ported
    // does not hear it (FormsPortMap.LegacyNameOf). RDCore.Forms.Avalonia's controls set it for each event they raise.
    internal bool ClickByRemoval { get; set; }

    // The class of the legacy control that the component was read from, where several are read as one class and no property says which: a UserForm's
    // TabStrip or one of its tabs. No document writes it.
    internal string? LegacyClass { get; init; }

    private FormFormat format;

    // The format of the component's form, which its root holds: FormXamlReader sets it from the document's namespace, and VB6FormReader for a form that
    // runs as VB6 runs it until it is ported.
    internal FormFormat Format
    {
        get => Root.format;
        set => format = value;
    }

    // The unit the code of the component's form reads lengths in, which its format says: VB6's for a VB6 form that is not ported, and pixels for
    // every other.
    internal CodeUnit CodeUnit => Format == FormFormat.VB6 ? CodeUnit.VB6 : CodeUnit.Pixel;

    private Encoding? ansi;

    // The ANSI code page the characters of KeyPress go through on a VB6 form that is not ported, which its root holds as it holds its unit, and
    // none on every other form.
    internal Encoding? Ansi
    {
        get => Root.ansi;
        set => ansi = value;
    }

    // The layout of the form whose root this is, where it has one: FormLayout.Of makes it.
    internal FormLayout? Layout { get; set; }

    private ILetCoercion? letCoercion;

    // How the program that runs the component's form converts a value to the type a member needs, which its root holds: RDFormsFormWindow gives it. A form in
    // a designer has none, as no program gives it a value.
    internal ILetCoercion LetCoercion
    {
        get => Root.letCoercion ?? throw new InvalidOperationException($"No program runs the form of {Name}: a value is converted on the form of an RDFormsFormWindow.");
        set => letCoercion = value;
    }

    // The layout of the component's form, or null where it has none.
    internal FormLayout? LayoutOfForm => Root.Layout;

    // What the layout knows of the component.
    internal LayoutPlace? Held { get; set; }

    // The form's root, or the topmost component this one is in where it is on no form.
    internal ComponentInstance Root
    {
        get
        {
            var root = this;
            while (root.Container is { } container)
                root = container;
            return root;
        }
    }

    // The unit of what states no ScaleMode on the component's form: a PictureBox made at run time, a Frame, a Scale with no coordinates.
    internal ScaleMode UnstatedScaleMode => CodeUnit == CodeUnit.VB6 ? ScaleMode.Twip : ScaleMode.Pixel;

    // Whether a component that has an Orientation, such as a ScrollBar, is horizontal: by its Orientation and, where it is Auto, by its shape.
    internal bool IsHorizontal => Get(Properties.Orientation) switch
    {
        ControlOrientation.Horizontal => true,
        ControlOrientation.Vertical => false,
        _ => Get(Properties.Width) > Get(Properties.Height),
    };

    /// <summary>
    /// The instance's index in its control array, or <see langword="null"/> when it is not in one.
    /// </summary>
    public int? Index { get; set; }

    /// <summary>
    /// The component this one is placed in, or <see langword="null"/> for a form's root and for a component placed in none.
    /// </summary>
    public ComponentInstance? Container { get; private set; }

    /// <summary>
    /// The components placed in this one, in the order they were placed (a designer file's order, for a form read from one):
    /// controls, which a designer draws in that order, and, for a root or a menu, its menu items.
    /// </summary>
    public IReadOnlyList<ComponentInstance> Contents => contents;

    // ControlsIndex: where the form's Controls lists the control, before those that have none. A ported form says it where its elements are in another order than
    // its former Controls. It isn't a property: no code and no designer has it.
    internal int? ControlsIndex { get; set; }

    // A form is two trees. Container and Contents are the one that code sees, where everything has a name. Holder and Arranged are the layout's, which has the
    // panels without a name too: what such a panel arranges is in the Contents of its own container, the nearest component with a name. A container whose
    // layout is its Contents keeps no second list.
    private List<ComponentInstance>? arranged;
    private ComponentInstance? panel;

    internal bool IsUnnamed { get; }

    // The component or the panel without a name that directly holds this one.
    internal ComponentInstance? Holder => panel ?? Container;

    // What this one directly holds, panels without a name included, in the order of the document: the order that places it. Contents has the order that
    // stacks it, which a program changes.
    internal IReadOnlyList<ComponentInstance> Arranged => arranged ?? contents;

    // The panel without a name that gives a form, a Frame, a PictureBox or a page its rows, its columns and its padding. What it holds is the component's.
    internal ComponentInstance? OwnArea { get; private set; }

    internal bool IsOwnArea => IsUnnamed && ReferenceEquals(Container?.OwnArea, this);

    // Places the component directly in a container or in a panel without a name of its own container, last unless an index among its Arranged says where.
    internal void ArrangeIn(ComponentInstance holder, int index = -1)
    {
        Holder?.arranged?.Remove(this);
        if (IsUnnamed)
            Container = holder.IsUnnamed ? holder.Container : holder;
        panel = holder.IsUnnamed ? holder : null;
        var among = holder.arranged ??= [.. holder.contents];
        among.Remove(this);
        among.Insert(index < 0 || index > among.Count ? among.Count : index, this);
    }

    // Makes a panel without a name, which is in the component and holds nothing yet, its own area.
    internal void TakeAsOwnArea(ComponentInstance area)
    {
        arranged?.Remove(area);
        OwnArea = area;
    }

    // Places the component at an index of its container's Contents, or last, and leaves it where the layout has it.
    internal void Restack(int index)
    {
        var container = Container!;
        container.arranged ??= [.. container.contents];
        container.contents.Remove(this);
        container.contents.Insert(index < 0 ? container.contents.Count : index, this);
    }

    // Every component and panel in this one, depth first, each one's in the order of its Arranged.
    internal IEnumerable<ComponentInstance> ArrangedDescendants()
    {
        var pending = new Stack<ComponentInstance>(Arranged.Reverse());
        while (pending.TryPop(out var child))
        {
            yield return child;
            for (var i = child.Arranged.Count - 1; i >= 0; i--)
                pending.Push(child.Arranged[i]);
        }
    }

    // Gives a copy of a component, whose contents are copied, the layout of what it holds. copyOf gives the copy of a component, and makes a panel's.
    internal void ArrangeAs(ComponentInstance source, Func<ComponentInstance, ComponentInstance> copyOf)
    {
        var pending = new Stack<(ComponentInstance Source, ComponentInstance Copy)>([(source, this)]);
        while (pending.TryPop(out var next))
        {
            var (from, to) = next;
            if (from.OwnArea is { } area)
            {
                to.OwnArea = copyOf(area);
                to.OwnArea.Container = to;
            }
            if (from.arranged is null)
                continue;
            to.arranged = [];
            foreach (var child in from.arranged)
            {
                var copy = copyOf(child);
                copy.ArrangeIn(to);
                if (child.IsUnnamed)
                    pending.Push((child, copy));
            }
        }
    }

    /// <summary>
    /// The properties a designer file gave this component that its class does not model, kept as they were read.
    /// </summary>
    public List<UnmodelledProperty> UnmodelledProperties { get; } = [];

    /// <summary>
    /// The components a designer file placed in this one whose class the model does not know, kept as they were read.
    /// </summary>
    public List<UnmodelledComponent> UnmodelledContents { get; } = [];

    /// <summary>
    /// Places this component in <paramref name="container"/>, and takes it out of the one it was in.
    /// </summary>
    /// <param name="container">The new container, or <see langword="null"/> to take the component out of its container.</param>
    /// <param name="index">Where among the container's contents to place it; a negative index, or one at or past the end, places it last.</param>
    /// <exception cref="InvalidOperationException">
    /// The placement is not one a form can hold: a root placed in anything, a menu item placed anywhere but in a root or another menu
    /// item, a control placed in a component that holds no controls, a page placed anywhere but in a MultiPage, anything but a page placed in
    /// a MultiPage, or a component placed in itself or in its own contents.
    /// </exception>
    public void SetContainer(ComponentInstance? container, int index = -1)
    {
        if (container is not null)
        {
            var placeable = Class.Kind switch
            {
                ComponentKind.Root => false,
                ComponentKind.Menu => container.Class.Kind is ComponentKind.Root or ComponentKind.Menu,
                _ => container.Class.IsContainer && ComponentClasses.CanHold(container.Class, Class),
            };
            if (!placeable)
                throw new InvalidOperationException($"{Class.ClassName} {Name} cannot be placed in {container.Class.ClassName} {container.Name}.");
            for (var ancestor = container; ancestor is not null; ancestor = ancestor.Container)
            {
                if (ReferenceEquals(ancestor, this))
                    throw new InvalidOperationException($"{Name} cannot be placed in itself or in its own contents.");
            }
        }

        // A component taken out of its form still converts as its program does.
        if (Container is not null)
            letCoercion = Root.letCoercion;
        var inherited = container is null || Container is null || ReferenceEquals(container, Container) ? null : InheritedProperties.Followed(this);
        Container?.contents.Remove(this);
        Holder?.arranged?.Remove(this);
        panel = null;
        Container = container;
        if (container is null)
            return;
        if (index < 0 || index >= container.contents.Count)
        {
            container.contents.Add(this);
            container.arranged?.Add(this);
        }
        else
        {
            if (container.arranged is { } among)
            {
                // Before the one it goes before, or before the panel that one is in.
                var next = container.contents[index];
                while (next.panel is { } around)
                    next = around;
                among.Insert(among.IndexOf(next), this);
            }
            container.contents.Insert(index, this);
        }
        RaiseInherited(inherited);
    }

    /// <summary>
    /// Every component in this one's contents, and in theirs, depth first, each component's contents in the order of its <see cref="Contents"/>.
    /// </summary>
    /// <returns>The descendants of this component, without this component.</returns>
    public IEnumerable<ComponentInstance> Descendants()
    {
        // an explicit stack, so a deep nesting costs neither the call stack nor a chain of nested enumerators.
        var pending = new Stack<IEnumerator<ComponentInstance>>();
        pending.Push(contents.GetEnumerator());
        try
        {
            while (pending.TryPeek(out var siblings))
            {
                if (!siblings.MoveNext())
                {
                    pending.Pop().Dispose();
                    continue;
                }

                var child = siblings.Current;
                yield return child;
                pending.Push(child.contents.GetEnumerator());
            }
        }
        finally
        {
            while (pending.TryPop(out var siblings))
                siblings.Dispose();
        }
    }

    /// <summary>
    /// The value of <paramref name="property"/>: the value set, the value made from the instance's other properties for a property
    /// that has one (a TextBox's <c>SelText</c>), or the one it has where nothing sets it: its container's, its class's usual size or default.
    /// </summary>
    /// <remarks>
    /// It does not ask whether the instance has the property: see <see cref="TryGet"/>.
    /// </remarks>
    /// <typeparam name="T">The property's value type.</typeparam>
    /// <param name="property">The property.</param>
    /// <returns>The property's value.</returns>
    /// <exception cref="ArgumentException">The instance's class does not have <paramref name="property"/>.</exception>
    public T Get<T>(PropertyDefinition<T> property)
    {
        RequireProperty(property);
        if (property.Read is { } read)
            return read(this);
        if (values.TryGetValue(property, out var value) && (typeof(T) != typeof(FormFont) || IsWhole(value)))
            return (T)value!;
        if (property.IsInheritable)
        {
            if (typeof(T) == typeof(FormFont))
                return (T)(object)InheritedProperties.FontOf(this, property);
            return InheritedProperties.HolderOf(this, property) is { } holder ? (T)holder.values[property]! : Class.DefaultOf(property);
        }
        return UsualSizes.Of(this, property) is { } size ? (T)(object)size : Class.DefaultOf(property);
    }

    /// <summary>
    /// The value of <paramref name="property"/>, boxed: the value set, the value made from the instance's other properties for a
    /// property that has one, or the class's default.
    /// </summary>
    /// <remarks>
    /// It does not ask whether the instance has the property: see <see cref="TryGet"/>.
    /// </remarks>
    /// <param name="property">The property.</param>
    /// <returns>The property's value.</returns>
    /// <exception cref="ArgumentException">The instance's class does not have <paramref name="property"/>.</exception>
    public object? GetBoxed(PropertyDefinition property)
    {
        RequireProperty(property);
        if (property.IsDerived)
            return property.Derived(this);
        if (values.TryGetValue(property, out var value) && IsWhole(value))
            return value;
        if (property.IsInheritable)
        {
            if (property.ValueType == typeof(FormFont))
                return InheritedProperties.FontOf(this, property);
            return InheritedProperties.HolderOf(this, property) is { } holder ? holder.values[property] : Class.DefaultOf(property);
        }
        return UsualSizes.Of(this, property) is { } size ? size : Class.DefaultOf(property);
    }

    // Whether a value the component holds is all of it: a font can leave parts of it to the container.
    private static bool IsWhole(object? value) => value is not FormFont { Inherited: not FormFontParts.None };

    // The font the component holds, with the parts it sets, or null where it holds none.
    internal FormFont? HeldFont(PropertyDefinition property) => values.TryGetValue(property, out var held) ? (FormFont)held! : null;

    /// <summary>
    /// The parts of a font property that the component has from its container.
    /// </summary>
    /// <param name="property">The property, such as <see cref="Properties.Font"/>.</param>
    /// <returns>
    /// Every part where nothing sets the property, fewer where some of them are set, and <see cref="FormFontParts.None"/> where the component sets them
    /// all. None as well for a property that is not a font, a root, and any component of a form in a format before 2026.1: nothing is inherited there.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    public FormFontParts InheritedParts(PropertyDefinition property)
    {
        ArgumentNullException.ThrowIfNull(property);
        return property.ValueType == typeof(FormFont) && InheritedProperties.IsInherited(Class, property) && Format == FormFormat.V2026_1
            ? HeldFont(property)?.Inherited ?? FormFontParts.All
            : FormFontParts.None;
    }

    /// <summary>
    /// Sets some parts of a font property and leaves the others as they are, as a program's <c>Label1.Font.Bold = True</c> does.
    /// </summary>
    /// <remarks>
    /// The parts set are the component's own from then on, even where its container's are the same. A part it had from its container still is
    /// (<see cref="InheritedParts"/>).
    /// </remarks>
    /// <param name="property">The property, such as <see cref="Properties.Font"/>.</param>
    /// <param name="font">The font that has the parts.</param>
    /// <param name="parts">The parts to set.</param>
    /// <returns><see langword="false"/>, with nothing changed, where the class does not have the property or it is not a font.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    public bool TrySet(PropertyDefinition property, FormFont font, FormFontParts parts)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (property.ValueType != typeof(FormFont) || !Class.Has(property))
            return false;
        var held = InheritedParts(property) == FormFontParts.None ? (FormFont)GetBoxed(property)!
            : HeldFont(property) ?? FormFont.Default with { Inherited = FormFontParts.All };
        return TrySet(property, held.With(font, parts));
    }

    /// <summary>
    /// The value of <paramref name="property"/>, boxed, where the instance has one.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <param name="value">The property's value; <see langword="null"/> where the instance has none.</param>
    /// <returns>
    /// <see langword="false"/> where the class does not have the property, or where the instance's other properties leave it without
    /// one: a ComboBox whose style is Dropdown List has no edit box, and no <c>SelStart</c>. VB refuses a program's read of it with 380,
    /// Invalid property value.
    /// </returns>
    public bool TryGet(PropertyDefinition property, out object? value)
    {
        var present = Class.Has(property) && property.IsPresent(this);
        value = present ? GetBoxed(property) : null;
        return present;
    }

    /// <summary>
    /// Whether <paramref name="property"/> is set on this instance, rather than its class's default or its container's value.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <returns><see langword="true"/> when the property is set.</returns>
    public bool IsSet(PropertyDefinition property) => values.ContainsKey(property);

    // The value the component holds of a property, or its class's default, whatever the property reads.
    internal T Stored<T>(PropertyDefinition<T> property)
    {
        RequireProperty(property);
        return values.TryGetValue(property, out var value) ? (T)value! : Class.DefaultOf(property);
    }

    /// <summary>
    /// The properties set on this instance, with their values.
    /// </summary>
    /// <remarks>
    /// A font that is set in part has the default for each part it leaves to the container (<see cref="InheritedParts"/>). A read of the property gives
    /// the whole font.
    /// </remarks>
    public IReadOnlyDictionary<PropertyDefinition, object?> SetValues => values;

    private Dictionary<PropertyDefinition, string>? picturePaths;

    /// <summary>
    /// The path of the file that the form's document names for a picture property, such as <c>assets/app.ico</c>, as the document writes it.
    /// </summary>
    /// <remarks>
    /// It is the document's, and not a value that code reads: the property itself has the picture's bytes, or is not set where the file was not read
    /// (<see cref="FormPictureOpener"/>). Setting or resetting the property forgets the path.
    /// </remarks>
    /// <param name="property">The property, such as <see cref="Properties.Picture"/>.</param>
    /// <returns>The path, or <see langword="null"/> where the document names no file for the property.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    public string? PicturePath(PropertyDefinition property)
    {
        ArgumentNullException.ThrowIfNull(property);
        return picturePaths?.GetValueOrDefault(property);
    }

    // Gives a picture property the file its document names, with the picture read from it, or with no value where none was.
    internal void ReadPicture(PropertyDefinition property, string path, byte[]? picture)
    {
        if (picture is null)
            Reset(property);
        else
            TryRead(property, picture);
        (picturePaths ??= [])[property] = path;
    }

    // Takes the paths of the pictures of another component, whose values this one was given.
    internal void TakePicturePaths(ComponentInstance source) => picturePaths = source.picturePaths is { } paths ? new(paths) : null;

    /// <summary>
    /// Sets <paramref name="property"/> to <paramref name="value"/>.
    /// </summary>
    /// <typeparam name="T">The property's value type.</typeparam>
    /// <param name="property">The property.</param>
    /// <param name="value">The value.</param>
    /// <returns>This instance.</returns>
    /// <exception cref="ArgumentException">The instance's class does not have <paramref name="property"/>.</exception>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> is <see langword="null"/> for a property whose assignment sets others, such as <c>SelText</c>.
    /// </exception>
    /// <remarks>
    /// An assignment can set other properties with it: a TextBox's <c>SelText</c> sets its <c>Value</c>, <c>SelStart</c> and
    /// <c>SelLength</c>. <see cref="PropertyChanged"/> is raised for each, once every value of the step is stored, with
    /// <paramref name="property"/> as <see cref="ComponentPropertyChangedEventArgs.AssignedProperty"/>.
    /// </remarks>
    public ComponentInstance Set<T>(PropertyDefinition<T> property, T value)
    {
        RequireProperty(property);
        Assign(property, value);
        return this;
    }

    /// <summary>
    /// Sets <paramref name="property"/> to <paramref name="value"/>, when the class has the property, the instance has it, and the
    /// property can hold the value.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <param name="value">The value.</param>
    /// <returns>
    /// <see langword="true"/> when the value was set; <see langword="false"/>, with nothing changed, otherwise. A program's assignment
    /// that is refused is VB's 380, Invalid property value.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> is <see langword="null"/> for a property whose assignment sets others, such as <c>SelText</c>.
    /// </exception>
    /// <remarks>
    /// An instance that has no value of the property refuses it (see <see cref="TryGet"/>). The assignment sets other properties as
    /// <see cref="Set{T}"/> does.
    /// </remarks>
    public bool TrySet(PropertyDefinition property, object? value)
    {
        if (!Class.Has(property) || !property.IsPresent(this) || !property.Accepts(value) || !property.AcceptsOn(this, value))
            return false;
        Assign(property, value);
        return true;
    }

    // A value as a form's file holds it, which a component loads as it is: a TextBox's text longer than its MaxLength is not cut.
    internal bool TryRead(PropertyDefinition property, object? value)
    {
        if (!Class.Has(property) || !property.Accepts(value))
            return false;
        Store([(property, value)], property);
        return true;
    }

    // A value a layout gives the component, past the property's coercion: an aligned control's place on its form.
    internal void Place<T>(PropertyDefinition<T> property, T value)
    {
        RequireProperty(property);
        Store([(property, value)], property);
    }

    // The same, of several properties at once: what handles the change of one sees all of them.
    internal void Place(IReadOnlyList<(PropertyDefinition Property, object? Value)> step) => Store(step, null);

    /// <summary>
    /// Clears <paramref name="property"/>, so it has its class's default again, or its container's value where it inherits the property.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <returns><see langword="true"/> when the property was set.</returns>
    public bool Reset(PropertyDefinition property)
    {
        picturePaths?.Remove(property);
        if (!values.TryGetValue(property, out var before))
            return false;
        var inherited = Followed(property);
        if (property.IsInheritable)
            before = GetBoxed(property);
        var turned = SizeToTurn(property);
        values.Remove(property);
        FormLayout.Changed(this, [(property, GetBoxed(property))], [before]);
        PropertyChanged?.Invoke(this, new ComponentPropertyChangedEventArgs(property, before, GetBoxed(property)));
        RaiseTurned(turned);
        RaiseInherited(inherited);
        return true;
    }

    /// <summary>
    /// The instance's name, with its index when it is in a control array.
    /// </summary>
    /// <returns>The instance's name, such as <c>Command1</c> or <c>Option1(2)</c>.</returns>
    public override string ToString() => Index is { } index ? $"{Name}({index})" : Name;

    private void Assign(PropertyDefinition property, object? value)
    {
        DialogButtons.TakeFromTheOthers(this, property, value);
        foreach (var step in property.Assignment(this, value))
            Store(step, property);
    }

    // The values are stored together, so the handler of each one's PropertyChanged sees all of them.
    private void Store(IReadOnlyList<(PropertyDefinition Property, object? Value)> step, PropertyDefinition? assigned)
    {
        var before = new object?[step.Count];
        List<InheritedValue>? inherited = null;
        (double Width, double Height)? turned = null;
        for (var i = 0; i < step.Count; i++)
        {
            before[i] = GetBoxed(step[i].Property);
            turned ??= SizeToTurn(step[i].Property);
            inherited ??= Followed(step[i].Property);
        }
        foreach (var (property, value) in step)
        {
            values[property] = value;
            picturePaths?.Remove(property);
        }

        FormLayout.Changed(this, step, before);
        for (var i = 0; i < step.Count; i++)
            PropertyChanged?.Invoke(this, new ComponentPropertyChangedEventArgs(step[i].Property, before[i],
                step[i].Property.IsInheritable ? GetBoxed(step[i].Property) : step[i].Value, assigned));
        RaiseTurned(turned);
        RaiseInherited(inherited);
    }

    // The size of a component before its Orientation changes, which turns a size that nothing sets; null for any other property.
    private (double Width, double Height)? SizeToTurn(PropertyDefinition property) =>
        ReferenceEquals(property, Properties.Orientation) ? (Get(Properties.Width), Get(Properties.Height)) : null;

    // Tells of the width and the height that a new Orientation gave: nothing sets them.
    private void RaiseTurned((double Width, double Height)? before)
    {
        if (before is not var (width, height))
            return;
        List<(PropertyDefinition Property, object? Value)> after = [];
        List<object?> had = [];
        Add(Properties.Width, width);
        Add(Properties.Height, height);
        if (after.Count == 0)
            return;
        FormLayout.Changed(this, after, [.. had]);
        for (var i = 0; i < after.Count; i++)
            PropertyChanged?.Invoke(this, new ComponentPropertyChangedEventArgs(after[i].Property, had[i], GetBoxed(after[i].Property)));

        void Add(PropertyDefinition<double> property, double value)
        {
            if (IsSet(property) || Get(property) == value)
                return;
            after.Add((property, Get(property)));
            had.Add(value);
        }
    }

    // What the components this one holds have of a property it may give them, before the property changes; null where nothing can change.
    // No assignment sets two properties that are inherited.
    private List<InheritedValue>? Followed(PropertyDefinition property) =>
        property.IsInheritable && contents.Count > 0 ? InheritedProperties.Followed(this, property) : null;

    // Tells each component whose value differs now that what it has from its container changed.
    private static void RaiseInherited(List<InheritedValue>? before)
    {
        foreach (var (component, property, value) in before ?? [])
        {
            if (component.PropertyChanged is { } changed && component.GetBoxed(property) is var now && !Equals(value, now))
                changed(component, new ComponentPropertyChangedEventArgs(property, value, now) { IsInherited = true });
        }
    }

    // Tells that the component is drawn at another place, though its Left, its Top or the ends of a Line are the same: what they count from moved.
    internal void RaiseMoved(bool across)
    {
        PropertyDefinition property = Class.Has(Properties.Left) ? across ? Properties.Left : Properties.Top : across ? Properties.X1 : Properties.Y1;
        if (PropertyChanged is { } changed && Class.Has(property) && GetBoxed(property) is var value)
            changed(this, new ComponentPropertyChangedEventArgs(property, value, value));
    }

    // Whether anything listens to the component's changes.
    internal bool IsFollowed => PropertyChanged is not null;

    private void RequireProperty(PropertyDefinition property)
    {
        if (!Class.Has(property))
            throw new ArgumentException($"{Class.ClassName} has no property {property.Name}.", nameof(property));
    }
}

/// <summary>
/// The data of <see cref="ComponentInstance.PropertyChanged"/>.
/// </summary>
/// <param name="property">The property whose value changed.</param>
/// <param name="before">The property's value before the change.</param>
/// <param name="after">The property's value after the change.</param>
/// <param name="assigned">
/// The property whose assignment made the change, or <see langword="null"/> for <paramref name="property"/> itself.
/// </param>
public sealed class ComponentPropertyChangedEventArgs(PropertyDefinition property, object? before, object? after, PropertyDefinition? assigned = null)
    : EventArgs
{
    /// <summary>
    /// The property whose value changed.
    /// </summary>
    public PropertyDefinition Property { get; } = property;

    /// <summary>
    /// The property whose assignment made the change: <see cref="Property"/> itself, or another that sets it, such as a TextBox's
    /// <c>SelText</c> for the <c>Value</c> it replaces.
    /// </summary>
    public PropertyDefinition AssignedProperty { get; } = assigned ?? property;

    // Whether the value is one the component has from its container, which changed it: nothing set the component's own.
    internal bool IsInherited { get; init; }

    /// <summary>
    /// The property's value before the change.
    /// </summary>
    public object? Before { get; } = before;

    /// <summary>
    /// The property's value after the change.
    /// </summary>
    public object? After { get; } = after;
}

/// <summary>
/// A property a designer file gave a component that its class does not model, kept as it was read.
/// </summary>
/// <param name="Name">The property's name, as the file spells it.</param>
/// <param name="Text">The property's value as the file wrote it: one line, or a block of lines for a property that has its own.</param>
public sealed record UnmodelledProperty(string Name, string Text);

/// <summary>
/// A component a designer file placed in another whose class the model does not know, such as an ActiveX control, kept as it was read.
/// </summary>
/// <param name="TypeName">The component's qualified type name, such as <c>MSComctlLib.ListView</c>.</param>
/// <param name="Name">The component's name.</param>
/// <param name="Position">How many of its container's modelled contents the file holds before it.</param>
/// <param name="Text">The component's block as the file wrote it, its own contents included.</param>
public sealed record UnmodelledComponent(string TypeName, string Name, int Position, string Text);
