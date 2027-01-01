namespace RDCore.Forms.Model;

/// <summary>
/// A class of the items a component holds as data, such as a list's or a StatusBar's, as a program sees it: its name, its collection's, and
/// the members of an item.
/// </summary>
public sealed class ItemClass
{
    // The one member that needs the item's control: RDFormsFormWindow.InvokeItem runs it.
    internal static readonly ItemMember EnsureVisible = new("EnsureVisible");

    // Every class of items. This is where an item gains a member, or a component a new class of items.
    internal static IReadOnlyList<ItemClass> All { get; } =
    [
        new(nameof(ListItem), "An item of a ListBox or ComboBox.", nameof(ListItems), "The items of a ListBox or ComboBox.",
            Properties.Items, ListItems.Of, shown: null,
            [
                Property<ListItem>("Text", "String", item => FormValue.FromString(item.Text)),
                Value,
                .. OfEveryItem(Property<ListItem>("Icon", "Picture", item => FormValue.FromObject(item.Icon),
                    (item, value) => item with { Icon = MethodArguments.Picture(value) })),
            ]),
        new(nameof(StatusBarItem), "An item of a StatusBar.", nameof(StatusBarItems), "The items of a StatusBar.",
            Properties.StatusBarItems, StatusBarItems.Of, new("Caption", "String", IsOptional: true),
            OfEveryItem(
                Text<StatusBarItem>("Caption", item => item.Caption, (item, text) => item with { Caption = text }),
                Text<StatusBarItem>("ToolTipText", item => item.ToolTipText, (item, text) => item with { ToolTipText = text }),
                Flag<StatusBarItem>("Enabled", item => item.Enabled, (item, flag) => item with { Enabled = flag }),
                Flag<StatusBarItem>("Visible", item => item.Visible, (item, flag) => item with { Visible = flag }),
                Property<StatusBarItem, double>("Width", "Double", item => FormValue.FromDouble(item.Width),
                    MethodArguments.Double, (item, width) => item with { Width = width }),
                Flag<StatusBarItem>("AutoSize", item => item.AutoSize, (item, flag) => item with { AutoSize = flag }),
                Flag<StatusBarItem>("Spring", item => item.Spring, (item, flag) => item with { Spring = flag }),
                Property<StatusBarItem, short>("Alignment", "Integer", item => FormValue.FromInteger((short)item.Alignment),
                    (component, value) => MethodArguments.Integer(component, value, FormError.InvalidUseOfNull),
                    (item, alignment) => item with { Alignment = (TextAlignment)alignment }),
                Property<StatusBarItem>("Icon", "Picture", item => FormValue.FromObject(item.Icon),
                    (item, value) => item with { Icon = MethodArguments.Picture(value) }))),
        new(nameof(TreeItem), "An item of a TreeView.", nameof(TreeItems), "The items of a TreeView, or those under one of its items.",
            Properties.TreeItems, component => TreeItems.Of(component), new("Text", "String", IsOptional: true),
            OfEveryItem(
                Text<TreeItem>("Text", item => item.Text, (item, text) => item with { Text = text }),
                Value,
                Flag<TreeItem>("Expanded", item => item.Expanded, (item, flag) => item with { Expanded = flag }),
                new("Items", "TreeItems", (items, item) => FormValue.FromObject(TreeItems.Of(items.Component, (TreeItem)item))),
                new("Parent", "TreeItem", (items, item) => FormValue.FromObject(((TreeItems)items).ParentOf((TreeItem)item))),
                new("FullPath", "String", (items, item) => FormValue.FromString(((TreeItems)items).FullPathOf((TreeItem)item))),
                EnsureVisible)),
        new(nameof(ListImage), "A picture of an ImageList.", nameof(ListImages), "The pictures of an ImageList.",
            Properties.ListImages, ListImages.Of, new("Picture", "Picture", IsOptional: true),
            OfEveryItem(Property<ListImage>("Picture", "Picture", item => FormValue.FromObject(item.Picture is { Length: > 0 } picture ? picture : null),
                (item, value) => item with { Picture = MethodArguments.Picture(value) ?? [] }))),
        new(nameof(Tab), "A tab of a TabStrip.", nameof(Tabs), "The tabs of a TabStrip.",
            Properties.Tabs, Tabs.Of, new("Caption", "String", IsOptional: true),
            OfEveryItem(
                Text<Tab>("Caption", item => item.Caption, (item, text) => item with { Caption = text }),
                Text<Tab>("ToolTipText", item => item.ToolTipText, (item, text) => item with { ToolTipText = text }),
                Flag<Tab>("Enabled", item => item.Enabled, (item, flag) => item with { Enabled = flag }),
                Flag<Tab>("Visible", item => item.Visible, (item, flag) => item with { Visible = flag }),
                Index((tabs, item, value) => ((Tabs)tabs).Move((Tab)item, MethodArguments.Long(tabs.Component, value))))),
    ];

    private readonly PropertyDefinition property;
    private readonly Func<ComponentInstance, ItemCollection> itemsOf;

    private ItemClass(string name, string description, string collectionName, string collectionDescription, PropertyDefinition property,
        Func<ComponentInstance, ItemCollection> itemsOf, MethodParameter? shown, ItemMember[] members)
    {
        (Name, Description, CollectionName, CollectionDescription) = (name, description, collectionName, collectionDescription);
        (this.property, this.itemsOf, Members) = (property, itemsOf, members);
        Add = shown is null ? null
            : new MethodDefinition("Add", new MethodParameter("Name", "String", IsOptional: true), shown,
                new MethodParameter("Index", "Long", IsOptional: true))
            {
                ReturnType = name,
            };
    }

    /// <summary>
    /// The name of an item's class in the <c>RDForms</c> library, such as <c>TreeItem</c>.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The name of the class of the collection the items are in, such as <c>TreeItems</c>.
    /// </summary>
    public string CollectionName { get; }

    /// <summary>
    /// The collection's <c>Add</c>, whose arguments <see cref="ItemCollection.Add"/> takes, or <see langword="null"/> where a program adds no item
    /// through the collection. A program can leave out any of them.
    /// </summary>
    public MethodDefinition? Add { get; }

    internal string Description { get; }

    internal string CollectionDescription { get; }

    internal IReadOnlyList<ItemMember> Members { get; }

    /// <summary>
    /// The class of an item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>Its class.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public static ItemClass Of(ComponentItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Named(item.GetType().Name);
    }

    /// <summary>
    /// The member of an item that has a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The member's name.</param>
    /// <returns>The member, or <see langword="null"/> when an item has none of that name.</returns>
    public ItemMember? Member(string name) => Members.FirstOrDefault(member => string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase));

    internal static ItemClass Named(string name) => All.First(itemClass => itemClass.Name == name);

    // The items a component holds, a TreeView's those under no other, or null for a component that holds none.
    internal static ItemCollection? ItemsOf(ComponentInstance component) =>
        All.FirstOrDefault(itemClass => component.Class.Has(itemClass.property))?.itemsOf(component);

    // What the item of a list or a tree stands for.
    private static ItemMember Value => Property<TextItem>("Value", "Variant", item => item.Value, (item, value) => item with { Value = value });

    // The members of a class of items: its own, between the two every item can be given and its place.
    private static ItemMember[] OfEveryItem(params ItemMember[] own) =>
    [
        Text<ComponentItem>("Name", item => item.Name, (item, text) => item with { Name = text }),
        Text<ComponentItem>("Tag", item => item.Tag, (item, text) => item with { Tag = text }),
        .. own.Any(member => member.Name == "Index") ? own : [.. own, Index()],
    ];

    // Its place among the others, read-only where nothing moves it.
    private static ItemMember Index(Func<ItemCollection, ComponentItem, FormValue, ComponentItem>? move = null) =>
        new("Index", "Long", (items, item) => FormValue.FromLong(items.IndexOf(item)), move);

    private static ItemMember Text<T>(string name, Func<T, string> read, Func<T, string, T> change) where T : ComponentItem =>
        Property<T, string>(name, "String", item => FormValue.FromString(read(item)), MethodArguments.String, change);

    private static ItemMember Flag<T>(string name, Func<T, bool> read, Func<T, bool, T> change) where T : ComponentItem =>
        Property<T, bool>(name, "Boolean", item => FormValue.FromBoolean(read(item)), MethodArguments.Boolean, change);

    // A property that is assigned the value of its type a program's value is let-coerced to.
    private static ItemMember Property<T, TValue>(string name, string typeName, Func<T, FormValue> read,
        Func<ComponentInstance, FormValue, TValue> coerce, Func<T, TValue, T> change) where T : ComponentItem =>
        new(name, typeName, (_, item) => read((T)item),
            (items, item, value) => items.Replace(items.IndexOf(item), change((T)item, coerce(items.Component, value))));

    // A property whose value is the item's own. It is read-only where nothing makes the item with another value.
    private static ItemMember Property<T>(string name, string typeName, Func<T, FormValue> read, Func<T, FormValue, T>? change = null) where T : ComponentItem =>
        new(name, typeName, (_, item) => read((T)item),
            change is null ? null : (items, item, value) => items.Replace(items.IndexOf(item), change((T)item, value)));
}

/// <summary>
/// A member a program reaches on an item: a property, which this reads and assigns, or a method that the form's window runs.
/// </summary>
public sealed class ItemMember
{
    private readonly Func<ItemCollection, ComponentItem, FormValue>? read;
    private readonly Func<ItemCollection, ComponentItem, FormValue, ComponentItem>? change;

    // A method.
    internal ItemMember(string name) => Definition = new(name);

    // A property: read from an item and the items it is among, and read-only where nothing changes them for a value.
    internal ItemMember(string name, string typeName, Func<ItemCollection, ComponentItem, FormValue> read,
        Func<ItemCollection, ComponentItem, FormValue, ComponentItem>? change = null)
    {
        Definition = new(name) { Value = new MethodParameter("Value", typeName), IsReadOnly = change is null };
        (this.read, this.change) = (read, change);
    }

    // How a program's code calls it, which the RDForms library describes it from.
    internal MethodDefinition Definition { get; }

    internal string Name => Definition.Name;

    /// <summary>
    /// For a property, its value: its type names what <see cref="Read"/> gives, and what a program's value is coerced to before
    /// <see cref="Assign"/> takes it. <see langword="null"/> for a method, which <c>RDFormsFormWindow.InvokeItem</c> runs.
    /// </summary>
    public MethodParameter? Value => Definition.Value;

    /// <summary>
    /// Reads the property of an item.
    /// </summary>
    /// <param name="component">The component that has the item, or had it.</param>
    /// <param name="item">The item, as it is or as it was before it was changed or moved.</param>
    /// <returns>
    /// The property's value now. Of an item that was removed, it is <paramref name="item"/>'s own: its <c>Index</c> is -1, and a tree's has no
    /// <c>Parent</c> and nothing under it. A picture is an object, the bytes of its file, and an item or a collection is an object too
    /// (<see cref="FormValue.FromObject"/>).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> or <paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> holds no items.</exception>
    /// <exception cref="FormErrorException">The member is a method: 438, Object doesn't support this property or method.</exception>
    public FormValue Read(ComponentInstance component, ComponentItem item)
    {
        var items = ItemCollection.Holding(component, item);
        if (read is null)
            throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
        return read(items, items.IndexOf(item) is >= 0 and var index ? items[index] : item);
    }

    /// <summary>
    /// Assigns the property of an item, as a program's code does: the component's items change, and its view follows. Assigning the <c>Index</c> of a
    /// <see cref="Tab"/> moves the tab.
    /// </summary>
    /// <param name="component">The component that has the item.</param>
    /// <param name="item">The item, as it is or as it was before it was changed or moved.</param>
    /// <param name="value">The value, which the program the form runs for converts to the property's type.</param>
    /// <returns>
    /// The item as assigned, with the same <see cref="ComponentItem.Identity"/>, whatever a handler of an event that the assignment raises does to
    /// the items.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> or <paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> holds no items.</exception>
    /// <exception cref="FormErrorException">
    /// The assignment is refused with VB's error, and changes nothing:
    /// <list type="bullet">
    /// <item><description>438 for a method, and 383 for a read-only property, whatever the value;</description></item>
    /// <item><description>381 for an item that was removed;</description></item>
    /// <item><description>13 for a value of another type, 94 for <c>Null</c>, and 6 for a number past the type's range;</description></item>
    /// <item><description>5 for a name another item has;</description></item>
    /// <item><description>380 for a value the property cannot hold, and 481 for a picture that is refused.</description></item>
    /// </list>
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="value"/> is to be converted to the property's type, and no <c>RDFormsFormWindow</c> was made for the component's form.
    /// </exception>
    public ComponentItem Assign(ComponentInstance component, ComponentItem item, FormValue value)
    {
        var items = ItemCollection.Holding(component, item);
        if (change is null)
            throw new FormErrorException(read is null ? FormError.ObjectDoesntSupportPropertyOrMethod : FormError.PropertyIsReadOnly(Name));
        return change(items, items[items.IndexOf(item)], value);
    }
}
