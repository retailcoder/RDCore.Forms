using RDCore.Forms.Libraries;
using RDCore.Forms.Model;

namespace RDCore.Forms.Porting;

/// <summary>
/// How one legacy library's forms port to RDForms: its types, members, events, ProgIDs, handler names and constants, and the unit
/// its code uses. A code-porting tool reads it to rewrite the code behind a VB6 form or a VBA UserForm.
/// </summary>
/// <remarks>
/// <para>
/// The map holds data only. Each lookup compares names without regard to case, as VBA does, and takes a name with or without its
/// library, so <c>TextBox</c> and <c>MSForms.TextBox</c> find the same entry. <see cref="LegacyTypeOf(string)"/> looks the other way,
/// and takes an RDForms class name with its library.
/// </para>
/// <para>
/// VB6's map has the common control that ports too, the ProgressBar of <c>MSComctlLib</c> (MSCOMCTL.OCX) and of <c>ComctlLib</c>
/// (COMCTL32.OCX): <see cref="TypeOf"/> finds a class of another library than <see cref="Library"/> by its name with its library only.
/// </para>
/// <para>
/// A lookup that finds nothing means the legacy name ports unchanged: RDForms has a type, member or event of that name and meaning.
/// Members with the same name and meaning in both libraries, such as <c>Caption</c>, <c>BackColor</c> and <c>List</c>, have no
/// entry. A member or an event that RDForms does not have keeps its name in its entry, as a ProgressBar's <c>Scrolling</c> and <c>Click</c>
/// do: the RDForms class has none of that name, which is what the code port reports.
/// </para>
/// <para>
/// A member or event every control has is held once, under <see cref="ExtenderClass"/>. A lookup on a class looks under the class
/// first, then under <see cref="ExtenderClass"/>. A lookup does not check that the class has the member: the tool asks only about
/// members its code uses.
/// </para>
/// </remarks>
public sealed class FormsPortMap
{
    /// <summary>
    /// The legacy class that holds the members and events every control has: <c>Control</c>, the extender of both libraries.
    /// </summary>
    public const string ExtenderClass = "Control";

    // The MSForms control that a form is read from as a MultiPage, and one of its tabs: what the component's own class doesn't say.
    internal const string TabStripClass = "TabStrip";
    internal const string TabClass = "Tab";

    private readonly Dictionary<string, TypePort> types;
    private readonly ILookup<string, TypePort> legacyClasses;
    private readonly Dictionary<string, MemberPort> members;
    private readonly Dictionary<string, EventPort> events;
    private readonly Dictionary<string, string> progIds;
    private readonly Dictionary<string, string> handlerObjects;
    private readonly Dictionary<string, string> constants;

    internal FormsPortMap(string library, LegacyUnit legacyUnit, IReadOnlyList<TypePort> types, IReadOnlyList<MemberPort> members,
        IReadOnlyList<EventPort> events, IEnumerable<(string ProgId, string RDFormsName)> progIds,
        IEnumerable<(string LegacyObject, string RDFormsObject)> handlerObjects, IEnumerable<(string Legacy, string RDForms)> constants,
        string? formWindowClass = null)
    {
        Library = library;
        LegacyUnit = legacyUnit;
        FormWindowClass = formWindowClass;
        Types = types;
        Members = members;
        Events = events;
        // A class of another library is found by its name with its library: MSComctlLib.ProgressBar.
        this.types = types.ToDictionary(t => string.Equals(t.LegacyLibrary, library, StringComparison.OrdinalIgnoreCase) ? t.LegacyName
            : $"{t.LegacyLibrary}.{t.LegacyName}", StringComparer.OrdinalIgnoreCase);
        legacyClasses = types.Where(t => t.Kind == TypePortKind.Class).ToLookup(t => t.RDFormsName, StringComparer.OrdinalIgnoreCase);
        this.members = members.ToDictionary(m => Key(m.LegacyClass, m.LegacyName), StringComparer.OrdinalIgnoreCase);
        this.events = events.ToDictionary(e => Key(e.LegacyClass, e.LegacyName), StringComparer.OrdinalIgnoreCase);
        this.progIds = progIds.ToDictionary(p => p.ProgId, p => p.RDFormsName, StringComparer.OrdinalIgnoreCase);
        this.handlerObjects = handlerObjects.ToDictionary(h => h.LegacyObject, h => h.RDFormsObject, StringComparer.OrdinalIgnoreCase);
        this.constants = constants.ToDictionary(c => c.Legacy, c => c.RDForms, StringComparer.OrdinalIgnoreCase);
        Constants = this.constants;
    }

    /// <summary>
    /// The map of VB6's <c>VB</c> library: VB6 forms, UserControls and PropertyPages.
    /// </summary>
    public static FormsPortMap VB6 { get; } = VB6PortData.Build();

    /// <summary>
    /// The map of the <c>MSForms</c> library: VBA UserForms.
    /// </summary>
    public static FormsPortMap MSForms { get; } = MSFormsPortData.Build();

    /// <summary>
    /// The legacy library's name, as its code qualifies a type with it: <c>VB</c> or <c>MSForms</c>.
    /// </summary>
    public string Library { get; }

    /// <summary>
    /// The unit the library's code uses for the places and sizes of controls and for mouse coordinates. A VB6 control's place is in
    /// its container's scale: see <see cref="PortUnit.ContainerLength"/>.
    /// </summary>
    public LegacyUnit LegacyUnit { get; }

    /// <summary>
    /// Every type entry, for a report.
    /// </summary>
    public IReadOnlyList<TypePort> Types { get; }

    /// <summary>
    /// Every member entry, for a report.
    /// </summary>
    public IReadOnlyList<MemberPort> Members { get; }

    /// <summary>
    /// Every event entry, for a report.
    /// </summary>
    public IReadOnlyList<EventPort> Events { get; }

    /// <summary>
    /// Every legacy constant the code port rewrites, and the RDForms constant or literal it writes for it, as VBA source text. The
    /// names compare without regard to case. A member's own constants, which convert with its values, are in its
    /// <see cref="ValuePort.Constants"/>, and take precedence over these where the constant is that member's value.
    /// </summary>
    public IReadOnlyDictionary<string, string> Constants { get; }

    /// <summary>
    /// The window class of the library's forms, as code that finds a form's window gives it to user32's <c>FindWindow</c>:
    /// <c>ThunderDFrame</c> for a UserForm; <see langword="null"/> for the VB6 map, which has none. A ported form is an RDForms window,
    /// so the code port reports a call given this class as <see cref="PortDiagnosticKind.FindWindowThunderDFrame"/>. Windows compares
    /// class names without regard to case.
    /// </summary>
    public string? FormWindowClass { get; }

    /// <summary>
    /// How a legacy type name ports.
    /// </summary>
    /// <param name="legacyName">
    /// The type's name, such as <c>TextBox</c>, <c>MSForms.TextBox</c>, <c>ReturnInteger</c> or, in VB6's map, <c>MSComctlLib.ProgressBar</c>.
    /// </param>
    /// <returns>The type's entry, or <see langword="null"/> when the name ports unchanged.</returns>
    public TypePort? TypeOf(string legacyName) => types.GetValueOrDefault(legacyName) ?? types.GetValueOrDefault(Unqualified(legacyName));

    /// <summary>
    /// The legacy class that ports to an RDForms class: what a host of a form that is not ported names a component's class by.
    /// </summary>
    /// <param name="rdFormsName">The class's name with its library, as <see cref="ComponentClass.TypeName"/> has it: <c>RDForms.TextBox</c>.</param>
    /// <returns>
    /// The entry of the legacy class, of kind <see cref="TypePortKind.Class"/>, and the first in <see cref="Types"/> where several port to
    /// the RDForms class; <see langword="null"/> when no class of the legacy library does, and when the class alone does not say which
    /// one does, as VB6's <c>HScrollBar</c> and <c>VScrollBar</c> for <c>RDForms.ScrollBar</c>: see
    /// <see cref="LegacyTypeOf(ComponentInstance)"/>.
    /// </returns>
    public TypePort? LegacyTypeOf(string rdFormsName) => legacyClasses[rdFormsName].FirstOrDefault(type => type.Orientation is null);

    /// <summary>
    /// The legacy class that ports to a component's class: what a host of a form that is not ported names the component's class by.
    /// </summary>
    /// <param name="component">The component, such as an <c>RDForms.ScrollBar</c>.</param>
    /// <returns>
    /// VB6's <c>HScrollBar</c> or <c>VScrollBar</c> for a scroll bar, by its <c>Orientation</c> and, where it is Auto, by its shape:
    /// <c>HScrollBar</c> where it is wider than it is tall. MSForms' <c>TabStrip</c> and <c>Tab</c> for the MultiPage that a UserForm's TabStrip is read
    /// as, and for its pages. For any other component, what <see cref="LegacyTypeOf(string)"/> gives for its class.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    public TypePort? LegacyTypeOf(ComponentInstance component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (component.LegacyClass is { } legacy && types.TryGetValue(legacy, out var known))
            return known;
        return legacyClasses[component.Class.TypeName].FirstOrDefault(type => type.Orientation is not { } orientation
            || component.IsHorizontal == (orientation == ControlOrientation.Horizontal));
    }

    /// <summary>
    /// How a legacy member of a class ports.
    /// </summary>
    /// <param name="legacyClass">The class the member is used on, such as <c>TextBox</c> or <c>MSForms.TextBox</c>.</param>
    /// <param name="member">The member's legacy name, such as <c>ControlTipText</c>.</param>
    /// <returns>
    /// The member's entry under the class, or else under <see cref="ExtenderClass"/>; <see langword="null"/> when the member ports
    /// unchanged.
    /// </returns>
    public MemberPort? MemberOf(string legacyClass, string member) =>
        members.GetValueOrDefault(Key(Unqualified(legacyClass), member)) ?? members.GetValueOrDefault(Key(ExtenderClass, member));

    /// <summary>
    /// The port that the program of a form that is not ported goes through for a member of one of its components: the member is another one
    /// of the model's, or its values are other ones there.
    /// </summary>
    /// <param name="modelled">The class of the component in the model, such as <see cref="ComponentClasses.CheckBox"/>.</param>
    /// <param name="legacyClass">The class the form names the component by, such as <c>CheckBox</c>.</param>
    /// <param name="member">The member's legacy name, such as <c>Alignment</c>.</param>
    /// <returns>
    /// The entry <see cref="MemberOf"/> gives, where it translates values, or names a member the class has no property or method of the legacy
    /// name for; a CheckBox's and an OptionButton's <c>Alignment</c>, which is the side of their box, is their <c>CheckAlign</c>, though the
    /// class has an <c>Alignment</c> of its own. <see langword="null"/> where the program reaches the class's own member.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public MemberPort? UnportedMemberOf(ComponentClass modelled, string legacyClass, string member)
    {
        ArgumentNullException.ThrowIfNull(modelled);
        ArgumentNullException.ThrowIfNull(legacyClass);
        ArgumentNullException.ThrowIfNull(member);
        return MemberOf(legacyClass, member) is { } port
            && (port.Value is not null || port.IsRenamed && modelled.Method(member) is null
                && (modelled.Property(member) is null || string.Equals(member, Properties.Alignment.Name, StringComparison.OrdinalIgnoreCase)))
            ? port
            : null;
    }

    /// <summary>
    /// How a handler of a legacy event of a class ports.
    /// </summary>
    /// <param name="legacyClass">The class that raises the event, such as <c>TextBox</c> or <c>MSForms.UserForm</c>.</param>
    /// <param name="legacyEvent">The event's legacy name, such as <c>Exit</c> or <c>QueryClose</c>.</param>
    /// <returns>
    /// The event's entry under the class, or else under <see cref="ExtenderClass"/>; <see langword="null"/> when its handlers port
    /// unchanged.
    /// </returns>
    public EventPort? EventOf(string legacyClass, string legacyEvent) =>
        events.GetValueOrDefault(Key(Unqualified(legacyClass), legacyEvent)) ?? events.GetValueOrDefault(Key(ExtenderClass, legacyEvent));

    /// <summary>
    /// The name a handler of an event a component raised has in the legacy library's code, or none where the legacy class raises no
    /// such event. A host that runs a form of legacy code, such as a VB6 form that is not ported, raises the event under this name, so
    /// that its <c>Text1_Change</c> and <c>Check1_Click</c> still run, and raises nothing where this is <see langword="null"/>: such a
    /// form hears the events its legacy library raises, and no other.
    /// </summary>
    /// <param name="source">The component that raised the event, such as a <c>RDForms.ComboBox</c>.</param>
    /// <param name="definition">The event the component raised.</param>
    /// <returns>
    /// <para>
    /// Where a class of the legacy library ports to the component's class, the event's legacy name where the legacy library declares it
    /// on that class (VB6.OLB for VB6, and MSCOMCTL.OCX for a ProgressBar), and <see langword="null"/> otherwise: VB6 declares Validated
    /// on no class, SelectionChanged on its PropertyPage only, and no Change on a CheckBox, an OptionButton or a ListBox. The legacy name of
    /// <see cref="RDCore.Forms.Model.Events.Changed"/> is <c>Change</c>; any other event's is its own.
    /// A Changed that a selection raised (an item of a list or a combo, a page, a tab) is <see langword="null"/> on every class:
    /// VB6 raises a Click alone for an item chosen, and the control raises that Click. It raises no event for a selected item that
    /// <c>RemoveItem</c> or <c>Clear</c> takes away, so the Click a ListBox raises for such a <c>RemoveItem</c> is <see langword="null"/> too.
    /// </para>
    /// <para>
    /// Where no class of the legacy library ports to it, such as a UserControl the project defines, the event's own name, and
    /// <see langword="null"/> for Changed.
    /// </para>
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="definition"/> is <see langword="null"/>.</exception>
    public string? LegacyNameOf(ComponentInstance source, EventDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(definition);
        var changed = ReferenceEquals(definition, RDCore.Forms.Model.Events.Changed);
        if (changed && source.ChangedBySelection
            || source.ClickByRemoval && ReferenceEquals(definition, RDCore.Forms.Model.Events.Click))
            return null;
        var name = changed ? "Change" : definition.Name;
        if (LegacyTypeOf(source) is not { } type)
            return changed ? null : name;
        return RDFormsLibraries.DeclaresEvent(type.LegacyLibrary, type.LegacyName, name) ? name : null;
    }

    /// <summary>
    /// The RDForms class a legacy ProgID names, as a literal given to <c>Controls.Add</c>.
    /// </summary>
    /// <param name="progId">The ProgID, such as <c>Forms.TextBox.1</c>, <c>VB.TextBox</c> or <c>MSComctlLib.ProgCtrl.2</c>.</param>
    /// <returns>
    /// The RDForms class name to write in its place, such as <c>RDForms.TextBox</c>, or <see langword="null"/> when the map has no
    /// class for it, which the code port reports as <see cref="PortDiagnosticKind.UnknownProgId"/>.
    /// </returns>
    public string? ProgIdOf(string progId) => progIds.GetValueOrDefault(progId);

    /// <summary>
    /// The object name an event handler of a legacy object is renamed to: <c>UserForm</c> to <c>Form</c>, so that
    /// <c>UserForm_Initialize</c> becomes <c>Form_Initialize</c>.
    /// </summary>
    /// <param name="legacyObject">The object part of a handler's name, before its underscore.</param>
    /// <returns>The RDForms object name, or <see langword="null"/> when the handler keeps its object name.</returns>
    public string? HandlerObjectOf(string legacyObject) => handlerObjects.GetValueOrDefault(legacyObject);

    /// <summary>
    /// The RDForms constant or literal a legacy constant is rewritten to.
    /// </summary>
    /// <param name="legacyConstant">The constant, such as <c>fmBorderStyleSingle</c>.</param>
    /// <returns>Its RDForms constant or literal, as VBA source text, or <see langword="null"/> when the constant ports unchanged.</returns>
    public string? ConstantOf(string legacyConstant) => constants.GetValueOrDefault(legacyConstant);

    private static string Key(string legacyClass, string name) => legacyClass + "." + name;

    private string Unqualified(string name) =>
        types.TryGetValue(name, out var type) ? type.LegacyName
        : name.Length > Library.Length + 1 && name[Library.Length] == '.' && name.StartsWith(Library, StringComparison.OrdinalIgnoreCase)
            ? name[(Library.Length + 1)..]
            : name;
}
