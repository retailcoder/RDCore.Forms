using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.SDK.Runtime.Libraries;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Libraries;

/// <summary>
/// The libraries RDForms describes: <c>VB</c>, the library of the VB6 forms and controls the RDForms model implements,
/// <c>MSComctlLib</c>, the library of the Windows Common Controls 6.0 (MSCOMCTL.OCX), <c>MSForms</c>, the Microsoft Forms 2.0 Object
/// Library (FM20.DLL), and <c>RDForms</c>, the library of RDForms' own forms and controls.
/// </summary>
/// <remarks>
/// <para>
/// <c>VB</c> is what <c>rdc export-library</c> reads from VB6.OLB, with each property and method of a modelled class that VB6.OLB
/// does not declare: Opacity, a Label's Picture, a control's ContextMenu, and the others <see cref="Additions"/> lists, and App's
/// PlatformVersion and ComponentVersion, which read the platform's versions. Each of these is
/// marked <see cref="MemberDescription.IsAddition"/>. The description keeps VB6.OLB's GUID and version, so a project's reference to VB6.OLB
/// finds it. Every member VB6.OLB declares stays in it, whether the model holds the member or not. A setting of VB6's designer that
/// VB6.OLB declares no member for, such as a UserControl's CanGetFocus, is not in it.
/// </para>
/// <para>
/// A member an addition shares its name with in VB6.OLB, such as a PictureBox's Picture for a Label's, gives the addition its type and its
/// accessors. Another addition takes its type from the model.
/// </para>
/// <para>
/// <c>MSComctlLib</c> is what <c>rdc export-library</c> reads from MSCOMCTL.OCX, as exported: it keeps the OCX's GUID and version, so
/// a project's reference to MSCOMCTL.OCX finds it, and it has no additions.
/// </para>
/// <para>
/// <c>MSForms</c> is what <c>rdc export-library</c> reads from FM20.DLL, as exported: it keeps its GUID and version, so a project's
/// reference to FM20.DLL finds it, and it has no additions.
/// </para>
/// <para>
/// <c>RDForms</c> has a class for each of the model's forms and controls, named as the model names it (<c>RDForms.Form</c>,
/// <c>RDForms.TextBox</c>), and one for each other class a port map ports a legacy class to, such as <c>RDForms.Control</c> and
/// <c>RDForms.DataObject</c>. It has the objects a ListBox's and a ComboBox's <c>Items</c> gives too, <c>RDForms.ListItems</c> and
/// <c>RDForms.ListItem</c>, those of a StatusBar's, <c>RDForms.StatusBarItems</c> and <c>RDForms.StatusBarItem</c>, those of a TreeView's,
/// <c>RDForms.TreeItems</c> and <c>RDForms.TreeItem</c>, and those an ImageList's <c>ListImages</c> gives, <c>RDForms.ListImages</c> and
/// <c>RDForms.ListImage</c>, which no legacy class ports to, and a TabStrip's <c>RDForms.Tabs</c> and <c>RDForms.Tab</c>. The model describes
/// all of these classes of items and collections (<see cref="ItemClass"/>). The library also has two modules:
/// <c>RDForms.Globals</c>, whose <c>Clipboard</c> is the system's clipboard, an <c>RDForms.DataObject</c>, and whose <c>Screen</c> is the
/// primary screen, an <c>RDForms.Screen</c> (a class with members of VB's <c>Screen</c>, whose <c>Width</c> and <c>Height</c> are in pixels), and
/// <c>RDForms.Units</c>, whose functions convert a length between pixels and twips, points or inches, each a <c>Double</c> in and out.
/// Every other class has, in this order and each only where a member of its name is not there already:
/// </para>
/// <list type="bullet">
/// <item>the members and events of the class of <c>VB</c> that VB6's port map ports to it, as <c>VB</c> describes them, its additions
/// included, except a ListBox's <c>Columns</c>, a number that RDForms does not have;</item>
/// <item>those of each class of <c>MSForms</c> that MSForms' port map ports to it, under the names that map gives them, and, for a control
/// a form's <c>Controls.Add</c> creates, those of MSForms' <c>Control</c>, where a control's extender members are;</item>
/// <item>the model's methods, the properties a program reaches and the model's events, typed as <c>VB</c> types its additions.</item>
/// </list>
/// <para>
/// A member of <c>VB</c> or <c>MSForms</c> that no object of the class answers is not declared: a TextBox of RDForms has no <c>LinkTopic</c>.
/// The class is not extensible either (<see cref="ClassDescription.IsExtensible"/>), so a name it does not declare is an error where the code is
/// compiled. A Form, an MDIForm, a UserControl and a PropertyPage are extensible, as their controls are members of them by their names, and so is
/// <c>RDForms.Control</c>, whose object is a control of any class. No program can have an object of an MDIForm, a UserControl, a PropertyPage or a
/// ReturnEffect: these keep every member that the legacy libraries and the model describe for them.
/// </para>
/// <para>
/// A class that no legacy class ports to takes the model's default member as its own. <c>RDForms</c> declares MSForms' enumerations by
/// their names and values (<c>fmScrollAction</c>, <c>fmScrollActionNoChange</c>), so their members are constants a program names as it names
/// MSForms'; it does not declare <c>fmPicPosition</c>, which no member takes. A type of MSForms takes the type that MSForms' port map ports it
/// to: a class of RDForms, or the type of a wrapper's value, as <c>ReturnBoolean</c>'s <c>Boolean</c>. A type of <c>VB</c> or of <c>MSForms</c> whose name <c>RDForms</c> does not declare is qualified with
/// its library (<c>MSForms.IFont</c>), and <c>RDForms</c> depends on <c>VB</c>, on <c>MSForms</c>, and on what they depend on. No type library
/// describes <c>RDForms</c>, so it has no GUID, and nothing in it is marked an addition.
/// </para>
/// <para>
/// A length in pixels is a Double in <c>RDForms</c>, as the model holds it, where <c>VB</c> and <c>MSForms</c> declare a Single: the
/// <c>Left</c>, <c>Top</c>, <c>Width</c> and <c>Height</c> of a form or a control, the argument of its <c>Move</c>, a container's scroll
/// position and extent, and a tab's fixed size. A Single keeps about seven digits, which a length in twips or in points loses when it is
/// converted to pixels and back. A length in a scale, such as <c>ScaleWidth</c>, <c>CurrentX</c> or a Line's <c>X1</c>, is the Single
/// VB declares.
/// </para>
/// </remarks>
public sealed class RDFormsLibraries : ILibrarySource
{
    /// <summary>
    /// The name of the library of VB6's forms and controls.
    /// </summary>
    public const string VB = "VB";

    /// <summary>
    /// The name of the library of the Windows Common Controls 6.0 (MSCOMCTL.OCX).
    /// </summary>
    public const string MSComctlLib = "MSComctlLib";

    /// <summary>
    /// The name of the Microsoft Forms 2.0 Object Library (FM20.DLL).
    /// </summary>
    public const string MSForms = "MSForms";

    /// <summary>
    /// The name of the library of RDForms' own forms and controls.
    /// </summary>
    public const string RDForms = "RDForms";

    /// <summary>
    /// The libraries RDForms describes. A description is built once, the first time it is asked for.
    /// </summary>
    public static RDFormsLibraries Instance { get; } = new();

    private readonly Lazy<LibraryDescription> exportedVB = new(() => Exported(VB));

    private readonly Lazy<LibraryDescription> vb;

    private readonly Lazy<LibraryDescription> commonControls = new(() => Exported(MSComctlLib));

    private readonly Lazy<LibraryDescription> msforms = new(() => Exported(MSForms));

    private readonly Lazy<LibraryDescription> rdforms;

    private RDFormsLibraries()
    {
        vb = new(() => DescribeVB(exportedVB.Value));
        rdforms = new(() => DescribeRDForms(vb.Value, exportedVB.Value, msforms.Value));
    }

    /// <inheritdoc/>
    public IEnumerable<string> Names => [VB, MSComctlLib, MSForms, RDForms];

    /// <inheritdoc/>
    public bool TryGet(string name, [NotNullWhen(true)] out LibraryDescription? description)
    {
        description = string.Equals(name, VB, StringComparison.OrdinalIgnoreCase) ? vb.Value
            : string.Equals(name, MSComctlLib, StringComparison.OrdinalIgnoreCase) ? commonControls.Value
            : string.Equals(name, MSForms, StringComparison.OrdinalIgnoreCase) ? msforms.Value
            : string.Equals(name, RDForms, StringComparison.OrdinalIgnoreCase) ? rdforms.Value
            : null;
        return description is not null;
    }

    /// <summary>
    /// What RDForms adds to VB6.OLB's <c>VB</c>: each member of a modelled class that VB6.OLB does not declare, as <c>Class.Member</c>,
    /// in the order of VB6.OLB's classes and then of the model's members. It adds no event: a VB6 form that is not ported hears only
    /// those VB6.OLB declares (<see cref="FormsPortMap.LegacyNameOf"/>).
    /// </summary>
    public IEnumerable<string> Additions =>
        vb.Value.Classes.SelectMany(declared => declared.Members.Where(member => member.IsAddition).Select(member => member.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => $"{declared.Name}.{name}"));

    // Whether a class of a legacy library (VB, MSForms or MSComctlLib) declares an event, as its type library does, before RDForms' additions.
    internal static bool DeclaresEvent(string library, string className, string eventName) =>
        LegacyClass(library, className) is { } declared
            && declared.Events.Any(raised => string.Equals(raised.Name, eventName, StringComparison.OrdinalIgnoreCase));

    // Whether a class of a legacy library (VB, MSComctlLib or MSForms) has a property that is not hidden, as its type library declares
    // it, before RDForms' additions.
    internal static bool DeclaresProperty(string library, string className, string propertyName) =>
        LegacyClass(library, className) is { } declared
            && declared.Members.Any(member => member.Kind is MemberKind.PropertyGet or MemberKind.PropertyLet or MemberKind.PropertySet
                && !member.IsHidden && string.Equals(member.Name, propertyName, StringComparison.OrdinalIgnoreCase));

    // A class of a legacy library as its type library declares it, or null for another library's or one the library does not have.
    private static ClassDescription? LegacyClass(string library, string className)
    {
        var exported = string.Equals(library, VB, StringComparison.OrdinalIgnoreCase) ? Instance.exportedVB.Value
            : string.Equals(library, MSForms, StringComparison.OrdinalIgnoreCase) ? Instance.msforms.Value
            : string.Equals(library, MSComctlLib, StringComparison.OrdinalIgnoreCase) ? Instance.commonControls.Value
            : null;
        return exported is null ? null : ClassOf(exported, className);
    }

    // A library's description as rdc export-library wrote it, from the embedded <name>.json.
    private static LibraryDescription Exported(string name)
    {
        using var stream = typeof(RDFormsLibraries).Assembly.GetManifestResourceStream($"{typeof(RDFormsLibraries).Namespace}.{name}.json")
            ?? throw new InvalidOperationException($"RDCore.Forms holds no {name}.json.");
        using var reader = new StreamReader(stream);
        return LibraryJson.Read(reader.ReadToEnd());
    }

    private static LibraryDescription DescribeVB(LibraryDescription exported) => exported with
    {
        FormatVersion = LibraryJson.CurrentFormatVersion,
        Classes = [.. exported.Classes.Select(declared => WithAdditions(declared, exported))],
    };

    private static LibraryDescription DescribeRDForms(LibraryDescription vb, LibraryDescription exported, LibraryDescription msforms)
    {
        var classNames = ComponentClasses.All.Select(modelled => modelled.ClassName)
            .Concat(new[] { FormsPortMap.VB6, FormsPortMap.MSForms }.SelectMany(map => map.Types)
                .Where(port => port.Kind == TypePortKind.Class).Select(port => Unqualified(port.RDFormsName)))
            .Except(ItemClass.All.SelectMany(items => new[] { items.Name, items.CollectionName }), StringComparer.OrdinalIgnoreCase).ToList();
        var enums = msforms.Enums.Where(declared => declared.Name != MSFormsPortData.UndeclaredEnumeration).ToList();
        var itemClasses = ItemClasses(exported).ToList();
        var screen = ScreenClass(exported);
        var own = classNames.Concat(itemClasses.Select(declared => declared.Name)).Append(screen.Name).Append(MarginClass.Name).Concat(enums.Select(declared => declared.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A legacy type whose name RDForms does not declare, by its library: VB's where both have one.
        var legacyTypes = vb.Classes.Select(declared => (declared.Name, Library: VB)).Concat(vb.Enums.Select(declared => (declared.Name, Library: VB)))
            .Concat(msforms.Classes.Select(declared => (declared.Name, Library: MSForms)))
            .Where(type => !own.Contains(type.Name))
            .DistinctBy(type => type.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(type => type.Name, type => type.Library, StringComparer.OrdinalIgnoreCase);
        string Qualified(string type) => !type.Contains('.') && legacyTypes.TryGetValue(type, out var library) ? $"{library}.{type}" : type;
        ParameterDescription QualifiedParameter(ParameterDescription parameter) => parameter with { Type = Qualified(parameter.Type) };
        ClassDescription Owned(ClassDescription declared) => declared with
        {
            IsAddition = false,
            Members = [.. declared.Members.Select(member => member with
            {
                IsAddition = false,
                // A page of an RDForms form is one of the form's controls, with a name of its own; a UserForm's is not, and MSForms does not state it.
                GivesControlsByName = member.GivesControlsByName || member is { Kind: MemberKind.PropertyGet, Type: "Pages" },
                Type = member.Type is { } type ? Qualified(type) : null,
                Parameters = [.. member.Parameters.Select(QualifiedParameter)],
            }).Select(WithDoubleLengths)],
            Events = [.. declared.Events.Select(raised => raised with { IsAddition = false, Parameters = [.. raised.Parameters.Select(QualifiedParameter)] })],
        };

        return new LibraryDescription
        {
            Name = RDForms,
            Description = "RDForms forms and controls",
            DependsOn = [.. new[] { LibraryIdentity.Of(vb) }.Concat(vb.DependsOn).Append(LibraryIdentity.Of(msforms)).Concat(msforms.DependsOn)
                .DistinctBy(dependency => dependency.Name, StringComparer.OrdinalIgnoreCase)],
            Enums = [.. enums.Select(declared => declared with { IsAddition = false }), Anchors, Docks, Themes],
            Classes = [.. classNames.Select(name => Owned(OwnClass(name, vb, exported, msforms))), .. itemClasses.Select(Owned), Owned(screen), MarginClass],
            Modules = [Globals, LengthConversions],
        };
    }

    // The names have a prefix: an enumeration's members are global in VBA, where Left and Right are functions.
    private static readonly EnumDescription Anchors = new()
    {
        Name = "AnchorConstants",
        Description = "The sides of its container that a control is held to. Add them up for more than one.",
        Members = [.. Enum.GetValues<AnchorSides>().Select(side => new EnumMemberDescription { Name = $"Anchor{side}", Value = (long)side })],
    };

    private static readonly EnumDescription Docks = new()
    {
        Name = "DockConstants",
        Description = "The edge of its container that a control is docked to.",
        Members = [.. Enum.GetValues<DockSide>().Select(side => new EnumMemberDescription { Name = $"Dock{side}", Value = (long)side })],
    };

    // A control's margin, an object with four numbers, whose default member is its text.
    private static readonly ClassDescription MarginClass = new()
    {
        Name = "Margin",
        IsExtensible = false,
        Description = "A control's distances from the sides of the room it is in, in pixels.",
        Members =
        [
            .. new[] { "Left", "Top", "Right", "Bottom" }.SelectMany(side => Accessors(side, "Double")),
            .. Accessors("Text", "String").Select(accessor => accessor with
            {
                DispId = 0,
                Description = "One number for four equal distances, or the left, the top, the right and the bottom ones, with commas between them.",
            }),
        ],
    };

    private static MemberDescription[] Accessors(string name, string type) =>
    [
        new() { Name = name, Kind = MemberKind.PropertyGet, Type = type },
        new() { Name = name, Kind = MemberKind.PropertyLet, Parameters = [Parameter("Value", type, byVal: true)] },
    ];

    // The values of a form's Theme. The names have a prefix: an enumeration's members are global in VBA.
    private static readonly EnumDescription Themes = new()
    {
        Name = "ThemeConstants",
        Description = "The colours a form is drawn in: the desktop's theme, light or dark.",
        Members = [.. Enum.GetValues<FormTheme>().Select(theme => new EnumMemberDescription { Name = $"Theme{theme}", Value = (long)theme })],
    };

    // The conversions between a form's units; the platform that runs the code computes them. A pixel is 1/96 inch.
    private static readonly ModuleDescription LengthConversions = new()
    {
        Name = "Units",
        Description = "Conversions of a length between pixels and twips, points or inches.",
        Members =
        [
            Conversion("TwipsToPixels", "Twips", "A length in twips, in pixels."),
            Conversion("PixelsToTwips", "Pixels", "A length in pixels, in twips."),
            Conversion("PointsToPixels", "Points", "A length in points, in pixels."),
            Conversion("PixelsToPoints", "Pixels", "A length in pixels, in points."),
            Conversion("InchesToPixels", "Inches", "A length in inches, in pixels."),
            Conversion("PixelsToInches", "Pixels", "A length in pixels, in inches."),
        ],
    };

    private static MemberDescription Conversion(string name, string parameter, string description) => new()
    {
        Name = name,
        Kind = MemberKind.Method,
        Type = "Double",
        Parameters = [Parameter(parameter, "Double", byVal: true)],
        Description = description,
    };

    // The names a program uses with no object before them, in any project that has RDForms.
    private static readonly ModuleDescription Globals = new()
    {
        Name = "Globals",
        Description = "The objects of RDForms that a program has without creating them.",
        Members =
        [
            new MemberDescription
            {
                Name = "Clipboard",
                Kind = MemberKind.PropertyGet,
                Type = "DataObject",
                Description = "The system's clipboard.",
            },
            new MemberDescription
            {
                Name = "Screen",
                Kind = MemberKind.PropertyGet,
                Type = "Screen",
                Description = "The primary screen.",
            },
        ],
    };

    // The primary screen: the members of VB's Screen that RDForms answers, with its size in pixels, as every length of a form is.
    private static ClassDescription ScreenClass(LibraryDescription exported)
    {
        var described = ClassOf(exported, "Screen")!;
        return described with
        {
            IsExtensible = false,
            Description = "The primary screen, and the mouse pointer.",
            DefaultInterface = null,
            IsDefaultInterfaceHidden = false,
            Members = [.. described.Members.Where(member => member.Name is "Width" or "Height" or "MousePointer" or "TwipsPerPixelX" or "TwipsPerPixelY")
                .Select(member => member.Name switch
                {
                    "Width" => member with { Description = "The screen's width, in pixels of 1/96 inch." },
                    "Height" => member with { Description = "The screen's height, in pixels of 1/96 inch." },
                    _ => member,
                })],
        };
    }

    // The model's classes of items (ItemClass), each after its collection's.
    private static IEnumerable<ClassDescription> ItemClasses(LibraryDescription exported)
    {
        static MemberDescription Get(string name, string type) => new() { Name = name, Kind = MemberKind.PropertyGet, Type = type };
        static MemberDescription Method(string name, params ParameterDescription[] parameters) =>
            new() { Name = name, Kind = MemberKind.Method, Parameters = [.. parameters] };
        static MemberDescription[] AddRemoveAndClear(MethodDefinition add) =>
        [
            Method("Add", [.. add.Parameters.Select(parameter => Parameter(parameter.Name, "Variant", byVal: true, optional: parameter.IsOptional))])
                with { Type = add.ReturnType },
            Method("Remove", Parameter("Index", "Variant", byVal: true)),
            Method("Clear"),
        ];
        foreach (var items in ItemClass.All)
        {
            yield return new ClassDescription
            {
                Name = items.CollectionName,
                IsExtensible = false,
                Description = items.CollectionDescription,
                Members =
                [
                    Get("Count", "Long"),
                    Get("Item", items.Name) with { DispId = 0, Parameters = [Parameter("Index", "Variant", byVal: true)] },
                    Get("_NewEnum", "Object") with { DispId = -4, IsHidden = true },
                    .. items.Add is { } add ? AddRemoveAndClear(add) : [],
                ],
            };
            yield return new ClassDescription
            {
                Name = items.Name,
                IsExtensible = false,
                Description = items.Description,
                Members = [.. items.Members.SelectMany(member => MethodMembers(member.Definition, exported))],
            };
        }
    }

    // The members whose values are lengths in pixels, which the model holds as Doubles; Move's are its arguments.
    internal static readonly HashSet<string> PixelLengths = new(StringComparer.OrdinalIgnoreCase)
    {
        "Left", "Top", "Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight", "Move", "ScrollLeft", "ScrollTop",
        "ScrollWidth", "ScrollHeight", "TabFixedWidth", "TabFixedHeight", "ListWidth", "ClientLeft", "ClientTop", "ClientWidth", "ClientHeight",
    };

    private static MemberDescription WithDoubleLengths(MemberDescription member)
    {
        static string Doubled(string type) => type == "Single" ? "Double" : type;
        return !PixelLengths.Contains(member.Name) ? member : member with
        {
            Type = member.Type is { } type ? Doubled(type) : null,
            Parameters = [.. member.Parameters.Select(parameter => parameter with { Type = Doubled(parameter.Type) })],
        };
    }

    private static string Unqualified(string rdformsName) =>
        rdformsName.StartsWith(RDForms + ".", StringComparison.OrdinalIgnoreCase) ? rdformsName[(RDForms.Length + 1)..] : rdformsName;

    private static ClassDescription? ClassOf(LibraryDescription library, string name) =>
        library.Classes.FirstOrDefault(declared => string.Equals(declared.Name, name, StringComparison.OrdinalIgnoreCase));

    // A class of RDForms: what VB's class has, then what MSForms' classes have under the names the port gives them, then what the model's class
    // has; neither legacy library's default interface, which RDForms does not declare.
    private static ClassDescription OwnClass(string name, LibraryDescription vb, LibraryDescription exported, LibraryDescription msforms)
    {
        bool PortsTo(TypePort port) => port.Kind == TypePortKind.Class && string.Equals(Unqualified(port.RDFormsName), name, StringComparison.OrdinalIgnoreCase);
        var fromVB = FormsPortMap.VB6.Types.Where(PortsTo).Select(port => ClassOf(vb, port.LegacyName)).OfType<ClassDescription>().FirstOrDefault();
        var fromMSForms = FormsPortMap.MSForms.Types.Where(PortsTo).Select(port => ClassOf(msforms, port.LegacyName)).OfType<ClassDescription>().ToList();
        var extender = ClassOf(msforms, FormsPortMap.ExtenderClass);
        var modelled = ComponentClasses.All.FirstOrDefault(candidate => string.Equals(candidate.ClassName, name, StringComparison.OrdinalIgnoreCase));

        var head = fromVB ?? fromMSForms.FirstOrDefault();
        var members = fromVB?.Members.ToList() ?? [];
        // VB's Columns of a ListBox is a number, how many columns its items run on into. It is no member of RDForms' class, where Columns names a list's
        // columns, as a DataGrid's.
        if (fromVB is { Name: "ListBox" })
            members.RemoveAll(member => member.Name == "Columns");
        if (fromVB is not null && modelled is not null)
        {
            // A property the window answers types its own member, unless VB's has the same type: VB's ListIndex, an Integer, is not the Long
            // SelectedIndex, and its Text, a String, is Value under another name.
            members.RemoveAll(member => FormsPortMap.VB6.MemberOf(fromVB.Name, member.Name) is var port && IsPortedToAnotherProperty(port, member.Name, modelled)
                && (port.Value is not null || modelled.Method(port.RDFormsName) is { Value: { } held } && held.TypeName != TypeOf(member)));
            // A member the port only renames is VB's under its RDForms name, with VB's type: VB's Style of a ComboBox is DropDownStyle.
            for (var at = 0; at < members.Count; at++)
                if (FormsPortMap.VB6.MemberOf(fromVB.Name, members[at].Name) is var port && IsPortedToAnotherProperty(port, members[at].Name, modelled))
                    members[at] = members[at] with { Name = port.RDFormsName };
            // A member whose values the port converts is typed as the model types it: a CheckBox's Value is a Variant, True, False or Null, not VB's Integer.
            // VB's hidden default member is the same value, and has the same type.
            for (var at = 0; at < members.Count; at++)
            {
                var valued = members[at] is { DispId: 0, IsHidden: true } && modelled.DefaultMember is { } itself ? itself : members[at].Name;
                if (FormsPortMap.VB6.MemberOf(fromVB.Name, valued) is { Value: not null } port
                    && string.Equals(port.RDFormsName, valued, StringComparison.OrdinalIgnoreCase)
                    && modelled.Property(valued) is { } property)
                    members[at] = Typed(members[at], TypeOf(property.ValueType));
            }
        }
        // The legacy events RDForms replaced: Change by Changed, BeforeUpdate and AfterUpdate by Validated, and a Click or a TabClick the model's
        // class has none of, where its value is the one concept (RDForms.Changed).
        bool Replaced(EventDescription legacy) => legacy.Name is "BeforeUpdate" or "AfterUpdate"
            || legacy.Name == "Change" && modelled is not null && modelled.Events.Any(raised => raised.Name == "Changed")
            || modelled is not null && legacy.Name == "Click" && !modelled.Events.Any(raised => raised.Name == "Click");
        var events = fromVB?.Events.Where(legacy => !Replaced(legacy)).ToList() ?? [];
        var vbNames = new VBNames(members.Select(member => member.Name).ToHashSet(StringComparer.OrdinalIgnoreCase),
            events.Select(raised => raised.Name).ToHashSet(StringComparer.OrdinalIgnoreCase));
        // A control Controls.Add creates has its extender's members, which MSForms declares on Control.
        var legacy = fromMSForms.SelectMany(declared => extender is not null && IsCreated(declared.Name) ? new[] { declared, extender } : [declared]).Distinct();
        foreach (var declared in legacy)
            AddFromMSForms(declared, keepsDispIds: ReferenceEquals(declared, head), vbNames, modelled, members, events, Replaced);

        if (modelled is not null)
            AddFromModel(modelled, members, events, exported, defaultMember: head is null);

        // Only what an object of the class answers is declared, whichever library describes it: VB's Stretch is the class's PictureSizeMode alone.
        if (HasObjects(name))
            members.RemoveAll(member => !IsAnswered(name, modelled, member));

        // VB's hidden default member of a String is the member RDForms names Value: code that writes the access out in full names it.
        if (modelled?.DefaultMember == P.TextValue.Name)
            for (var at = 0; at < members.Count; at++)
                if (members[at] is { DispId: 0, IsHidden: true } hidden && TypeOf(hidden) == "String")
                    members[at] = hidden with { WrittenAs = new RDCore.SDK.Semantics.DefaultMemberNames(null, modelled.DefaultMember) };

        // The Name Let of a control or a menu, which renames only one a program added (FormDefinition.RenameControl).
        if (modelled is not null && modelled.Kind != ComponentKind.Root)
        {
            members.RemoveAll(member => member.Kind == MemberKind.PropertyLet && member.Name == NameMember);
            var get = members.FindIndex(member => member.Name == NameMember);
            members.Insert(get + 1, new MemberDescription
            {
                Name = NameMember,
                Kind = MemberKind.PropertyLet,
                DispId = members[get].DispId,
                Description = NameLetDescription,
                Parameters = [Parameter("Value", "String", byVal: true)],
            });
        }

        // RDForms names what VB calls Align Dock, on every control that has a place, and names a form's default and cancel buttons in its
        // DefaultButtonName and CancelButtonName, in place of each button's Default and Cancel. The model keeps the three for former documents.
        members.RemoveAll(member => RemovedNames.Contains(member.Name));

        var described = head ?? new ClassDescription();
        // VB describes each of its two scroll bars by its orientation.
        var isScrollBar = fromVB is not null && FormsPortMap.VB6.TypeOf(fromVB.Name) is { Orientation: not null };
        return described with
        {
            Name = name,
            Description = isScrollBar ? ScrollBarDescription : described.Description,
            DefaultInterface = null,
            IsDefaultInterfaceHidden = false,
            Implements = AlsoIs(name),
            IsExtensible = AnswersOtherNames(name),
            Members = [.. members],
            Events = [.. events],
        };
    }

    // The members of the legacy classes that no class of RDForms has.
    private static readonly HashSet<string> RemovedNames = new(StringComparer.OrdinalIgnoreCase) { P.Align.Name, P.Default.Name, P.Cancel.Name };

    // The classes whose objects answer names that the class does not declare: a root's controls, by their names, and whatever control a Control is.
    private static bool AnswersOtherNames(string name) => name is "Form" or "MDIForm" or "UserControl" or "PropertyPage" or FormsPortMap.ExtenderClass;

    // Whether a program can have an object of the class, to ask what it answers. No form is hosted on the three other roots, and no event gives a ReturnEffect:
    // these classes keep what the legacy libraries and the model describe.
    private static bool HasObjects(string name) => name is not ("MDIForm" or "UserControl" or "PropertyPage" or "ReturnEffect");

    // Whether an object of the class answers an accessor that a legacy library describes: one of the model's class, or what the form's host answers beside it.
    // A property that only a form's file sets is answered: assigning it says so (error 382). A Control answers what any control does.
    private static bool IsAnswered(string name, ComponentClass? modelled, MemberDescription member)
    {
        if (name == FormsPortMap.ExtenderClass)
            return ComponentClasses.All.Any(control => control.Kind == ComponentKind.Control && IsAnswered(control.ClassName, control, member));
        if (modelled is null)
            return !AnsweredMembers.TryGetValue(name, out var answered) || answered.Contains(member.Name, StringComparer.OrdinalIgnoreCase);
        if (member is { DispId: 0, IsHidden: true })
            return modelled.DefaultMember is not null;
        if (modelled.Method(member.Name) is { } method)
            return member.Kind is MemberKind.PropertyGet or MemberKind.Method || method is { IsProperty: true, IsReadOnly: false };
        return modelled.Property(member.Name) is { } property ? !modelled.IsNotAvailableAtRunTime(property)
            : HostMembers(modelled).Contains(member.Name, StringComparer.OrdinalIgnoreCase);
    }

    // What the host of a form answers on a component beside what the model's class has.
    private static IEnumerable<string> HostMembers(ComponentClass modelled) =>
    [
        NameMember,
        .. modelled.Kind == ComponentKind.Root ? ["Controls", "Show", "Hide", "PopupMenu"] : new[] { "Index" },
        .. modelled.HasContainer ? ["Container"] : Array.Empty<string>(),
        .. modelled.Property(P.Font.Name) is null ? [] : new[] { "FontBold", "FontItalic", "FontName", "FontSize", "FontStrikethru", "FontUnderline" },
        .. modelled == ComponentClasses.Form || modelled == ComponentClasses.PictureBox
            ? ["Circle", "Cls", "CurrentX", "CurrentY", "Line", "PaintPicture", "Point", "PSet", "Scale"] : Array.Empty<string>(),
    ];

    // What the objects of a class that is not a component answer, where MSForms describes more: the rest is its designer's, or a drag's.
    private static readonly Dictionary<string, string[]> AnsweredMembers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Controls"] = ["Add", "Clear", "Count", "Item", "Remove", "_NewEnum"],
        ["DataObject"] = ["Clear", "GetFormat", "GetText", "SetText"],
        ["Pages"] = ["Add", "Clear", "Count", "Enum", "Item", "Remove", "_NewEnum"],
    };

    private const string ScrollBarDescription = "Provides a scroll bar, horizontal or vertical by its Orientation.";

    private const string NameMember = "Name";

    private const string NameLetDescription =
        "Renames a control that a program added with Controls.Add. A control of the form's file keeps its name: assigning it is error 382.";

    // The classes an object of an RDForms class is as well. A control's font is one object for VB's Font, a stdole.StdFont, and for MSForms', an RDForms.Font.
    private static ImmutableArray<string> AlsoIs(string name) =>
        string.Equals(name, "Font", StringComparison.OrdinalIgnoreCase) ? ["stdole.StdFont"] : [];

    private static bool IsCreated(string msformsClass) => FormsPortMap.MSForms.ProgIdOf($"Forms.{msformsClass}.1") is not null;

    // Whether a legacy member is the model's property of another name, which the model's class has no property of the member's own name for: VB's Style
    // of a ListBox is RDForms' CheckBoxes, and its ListIndex the SelectedIndex that the window answers. The Alignment of a CheckBox and an OptionButton is
    // their CheckAlign, though the model has an Alignment, which aligns their caption.
    private static bool IsPortedToAnotherProperty([NotNullWhen(true)] MemberPort? port, string legacyName, ComponentClass modelled)
    {
        bool IsModelled(string name) => modelled.Property(name) is not null || modelled.Method(name) is { IsProperty: true };
        return port is not null && port.IsRenamed && IsModelled(port.RDFormsName)
            && (!IsModelled(legacyName) || string.Equals(legacyName, P.Alignment.Name, StringComparison.OrdinalIgnoreCase));
    }

    // Whether RDForms renames a member of VB6.OLB's class to the name, or holds in a property of the name what VB says by its class: a scroll
    // bar's Orientation. The VB library describes forms that are not ported, so it gains no member of such a name.
    private static bool IsRDFormsNewName(string legacyClass, string name) => FormsPortMap.VB6.Members.Any(port => port.IsRenamed
        && string.Equals(port.LegacyClass, legacyClass, StringComparison.OrdinalIgnoreCase)
        && string.Equals(port.RDFormsName, name, StringComparison.OrdinalIgnoreCase))
        || FormsPortMap.VB6.TypeOf(legacyClass) is { Orientation: not null } && string.Equals(P.Orientation.Name, name, StringComparison.OrdinalIgnoreCase);

    // The names of the members and events VB's class declares.
    private sealed record VBNames(IReadOnlySet<string> Members, IReadOnlySet<string> Events);

    // A class of MSForms' members and events, under the names MSForms' port map gives them, each where its class has no member of that name; a member's
    // dispatch identifier where the class takes its default member from this one. A member or an event VB's class has too is reconciled with VB's.
    private static void AddFromMSForms(ClassDescription declared, bool keepsDispIds, VBNames vb, ComponentClass? modelled, List<MemberDescription> members,
        List<EventDescription> events, Func<EventDescription, bool> replaced)
    {
        var known = members.Select(member => member.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var accessors in declared.Members.GroupBy(member => member.Name, StringComparer.OrdinalIgnoreCase))
        {
            var port = FormsPortMap.MSForms.MemberOf(declared.Name, accessors.Key);
            // A member whose values the port converts to another property's, as ListStyle's to CheckBoxes, is that property's: the model types it.
            // So is one the port renames to a property the window answers, as ListIndex to SelectedIndex, a Long, and a ListBox's Value to
            // SelectedValue, though the model has a Value of its own.
            if (modelled is not null && port is { IsRenamed: true } && (modelled.Method(port.RDFormsName) is { IsProperty: true }
                || port.Value is not null && IsPortedToAnotherProperty(port, accessors.Key, modelled)))
                continue;

            var name = port?.RDFormsName ?? accessors.Key;
            var ported = accessors.Select(member => member with
            {
                Name = name,
                DispId = keepsDispIds ? member.DispId : null,
                Type = member.Type is { } type ? MSFormsType(type) : null,
                Parameters = [.. member.Parameters.Select(parameter => parameter with { Type = MSFormsType(parameter.Type) })],
            }).ToList();
            if (known.Add(name))
                members.AddRange(ported);
            else if (vb.Members.Contains(name))
                Reconcile(members, name, ported);
        }

        var raised = events.Select(known => known.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var legacyEvent in declared.Events.Where(legacy => !replaced(legacy)))
        {
            var ported = FormsPortMap.MSForms.EventOf(declared.Name, legacyEvent.Name);
            var portedEvent = ported is null
                ? legacyEvent with { Parameters = [.. legacyEvent.Parameters.Select(parameter => parameter with { Type = MSFormsType(parameter.Type) })] }
                : legacyEvent with
                {
                    Name = ported.RDFormsName,
                    Parameters = [.. ported.Parameters.Select(parameter => Parameter(parameter.Name, Unqualified(parameter.RDFormsType), byVal: !parameter.ByRef))],
                };
            if (raised.Add(portedEvent.Name))
                events.Add(portedEvent);
            else if (vb.Events.Contains(portedEvent.Name)
                && events.FindIndex(known => string.Equals(known.Name, portedEvent.Name, StringComparison.OrdinalIgnoreCase)) is var at and >= 0
                && Extends(portedEvent.Parameters, events[at].Parameters))
                events[at] = events[at] with { Parameters = portedEvent.Parameters };
        }
    }

    // A member both VB's class and MSForms' declare, as RDForms has it, where VB's was: the accessors of the one whose parameter list is wider, with VB's
    // dispatch identifiers; typed Object where MSForms types it Object, as a control's Parent is a Frame or a Page as well as a form; and writable where
    // either library's is, with the Property Let or Set only MSForms has, of the member's type. Where neither is wider, VB's types stand.
    private static void Reconcile(List<MemberDescription> members, string name, List<MemberDescription> msforms)
    {
        bool Named(MemberDescription member) => string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase);
        var at = members.FindIndex(Named);
        var vb = members.Where(Named).ToList();
        members.RemoveAll(Named);

        var reconciled = IsWider(Primary(msforms), Primary(vb))
            ? [.. msforms.Select(member => member with { DispId = vb.FirstOrDefault(known => known.Kind == member.Kind)?.DispId ?? Primary(vb)?.DispId })]
            : vb;
        if (TypeOf(Primary(msforms)) == "Object" && TypeOf(Primary(reconciled)) is { } type && type != "Object")
            reconciled = [.. reconciled.Select(member => Typed(member, "Object"))];
        if (Primary(reconciled) is { Kind: MemberKind.PropertyGet } get)
        {
            reconciled.AddRange([.. msforms.Where(member => member.Kind is MemberKind.PropertyLet or MemberKind.PropertySet
                    && !reconciled.Any(known => known.Kind == member.Kind))
                .Select(member => Typed(member, get.Type) with { DispId = get.DispId })]);
        }
        members.InsertRange(at, reconciled);
    }

    // A member's Property Get, or else its method.
    private static MemberDescription? Primary(IReadOnlyList<MemberDescription> accessors) =>
        accessors.FirstOrDefault(member => member.Kind == MemberKind.PropertyGet) ?? accessors.FirstOrDefault(member => member.Kind == MemberKind.Method);

    // The type a member reads, or a property's assignment takes.
    private static string? TypeOf(MemberDescription? member) =>
        member?.Kind is MemberKind.PropertyLet or MemberKind.PropertySet ? member.Parameters.LastOrDefault()?.Type : member?.Type;

    private static MemberDescription Typed(MemberDescription member, string? type) => member.Kind switch
    {
        MemberKind.PropertyLet or MemberKind.PropertySet when member.Parameters.Length > 0 =>
            member with { Parameters = member.Parameters.SetItem(member.Parameters.Length - 1, member.Parameters[^1] with { Type = type ?? "Variant" }) },
        MemberKind.PropertyGet => member with { Type = type },
        _ => member,
    };

    // Whether a call of the other member is a call of this one, which takes more: of the same kind, it needs no more arguments, takes at least as many,
    // and needs fewer or takes more. MSForms' Move takes five optional arguments where VB's needs one of four.
    private static bool IsWider(MemberDescription? member, MemberDescription? other)
    {
        if (member is null || other is null || member.Kind != other.Kind)
            return false;
        static int Required(MemberDescription described) => described.Parameters.Count(parameter => !parameter.IsOptional && !parameter.IsParamArray);
        var (required, otherRequired) = (Required(member), Required(other));
        var (total, otherTotal) = (member.Parameters.Length, other.Parameters.Length);
        return required <= otherRequired && total >= otherTotal && (required < otherRequired || total > otherTotal);
    }

    // Whether an event's parameters are the other's, then more: a handler of MSForms' DblClick takes Cancel, VB's takes none.
    private static bool Extends(IReadOnlyList<ParameterDescription> parameters, IReadOnlyList<ParameterDescription> other) =>
        parameters.Count > other.Count
        && other.Select((parameter, index) => string.Equals(parameter.Name, parameters[index].Name, StringComparison.OrdinalIgnoreCase)).All(same => same);

    // A type of MSForms, as RDForms has it: the type MSForms' port map ports it to; an enumeration, RDForms' of its name; another, as MSForms names it.
    private static string MSFormsType(string type)
    {
        var name = type.StartsWith(MSForms + ".", StringComparison.OrdinalIgnoreCase) ? type[(MSForms.Length + 1)..] : type;
        if (name.Contains('.'))
            return type;

        return FormsPortMap.MSForms.TypeOf(name) is { } port ? Unqualified(port.RDFormsName) : name;
    }

    // What the model's class has whose name the class does not have yet: its methods first, as a running program reaches one where a property
    // has its name, then the properties a program reaches, then its events. A class that no legacy class ports to takes the model's default
    // member as its own, as a type library marks it.
    private static void AddFromModel(ComponentClass modelled, List<MemberDescription> members, List<EventDescription> events, LibraryDescription exported,
        bool defaultMember)
    {
        var known = members.Select(member => member.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var settings = DesignerSettings.GetValueOrDefault(modelled.ClassName) ?? [];
        var added = new List<MemberDescription>();
        foreach (var method in modelled.Methods.Where(method => known.Add(method.Name)))
            added.AddRange(MethodMembers(method, exported));
        foreach (var property in modelled.Properties.Where(property => !modelled.IsNotAvailableAtRunTime(property)
            && !settings.Contains(property.Name, StringComparer.OrdinalIgnoreCase) && known.Add(property.Name)))
            added.AddRange(PropertyAccessors(property, modelled.IsReadOnlyAtRunTime(property), exported));
        if (HasObjects(modelled.ClassName))
            foreach (var name in HostMembers(modelled).Where(known.Add))
                added.AddRange(SharedAccessors(name, exported)!.Select(accessor => accessor with { DispId = null }));
        members.AddRange(defaultMember
            ? added.Select(member => string.Equals(member.Name, modelled.DefaultMember, StringComparison.OrdinalIgnoreCase) ? member with { DispId = 0 } : member)
            : added);

        var raised = events.Select(known => known.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        events.AddRange(modelled.Events.Where(modelledEvent => raised.Add(modelledEvent.Name)).Select(modelledEvent => new EventDescription
        {
            Name = modelledEvent.Name,
            Parameters = [.. modelledEvent.Parameters.Select(parameter => Parameter(parameter.Name, parameter.TypeName, parameter.IsByVal))],
        }));
    }

    // A class with what its modelled classes have and VB6.OLB does not declare, then what RD-VBA adds to it; any other class is as exported.
    private static ClassDescription WithAdditions(ClassDescription declared, LibraryDescription exported)
    {
        var modelled = ModelledAs(declared.Name);
        var platform = PlatformAdditions.GetValueOrDefault(declared.Name) ?? [];
        if (modelled.Count == 0 && platform.Length == 0)
            return declared;

        var members = declared.Members.ToList();
        bool Declared(string name) => members.Any(member => string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase));
        // A method the window answers for comes first: a running program reaches it where a model property has its name. What a list's Items,
        // SelectedItem, SelectedValue and ItemsSource give is RDForms' own, which VB does not declare, and so are its ValueMember and DisplayMember, and any control's
        // Anchor, Margin, Dock, GridRow and GridColumn, and a form's limits; a Frame's Controls and ActiveControl are MSForms'.
        foreach (var modelledClass in modelled)
        {
            foreach (var method in modelledClass.Methods.Where(method => !Declared(method.Name) && !IsRDFormsNewName(declared.Name, method.Name)
                && !ReferenceEquals(method, Methods.Items) && !ReferenceEquals(method, Methods.SelectedItem) && !ReferenceEquals(method, Methods.SelectedValue)
                && !ReferenceEquals(method, Methods.ItemsSource)
                && !ReferenceEquals(method, Methods.Controls) && !ReferenceEquals(method, Methods.ActiveControl)))
                members.AddRange(Added(MethodMembers(method, exported)));
            var settings = DesignerSettings.GetValueOrDefault(declared.Name) ?? [];
            foreach (var property in modelledClass.Properties.Where(property => !modelledClass.IsNotAvailableAtRunTime(property) && !Declared(property.Name)
                && !ReferenceEquals(property, P.ValueMember) && !ReferenceEquals(property, P.DisplayMember) && FormLayout.Has(FormFormat.VB6, property)
                // A VB6 form that is not ported has no Theme.
                && !ReferenceEquals(property, P.Theme)
                && !IsRDFormsNewName(declared.Name, property.Name) && !settings.Contains(property.Name, StringComparer.OrdinalIgnoreCase)))
                members.AddRange(Added(PropertyAccessors(property, modelledClass.IsReadOnlyAtRunTimeOnAVisualBasic6Form(property), exported)));
        }
        // Asked of the members before any is added, so that a property's Let follows its Get.
        members.AddRange(Added(platform.Where(member => !Declared(member.Name)).ToList()));
        // No event: a VB6 form that is not ported hears only the events VB6.OLB declares (FormsPortMap.LegacyNameOf).
        return declared with { Members = [.. members] };
    }

    // What RD-VBA adds to a class of VB6.OLB that no model class implements: App's PlatformVersion and ComponentVersion(Name), read-only, which give the
    // platform's version and that of one of its components ("RDCore", "RDCore.SDK", "RDCore.Forms"), and its KeepSystemTheme, read and written, whether
    // the program's forms take the system's theme variant (True) or stay light (False).
    private static readonly Dictionary<string, MemberDescription[]> PlatformAdditions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["App"] =
        [
            new MemberDescription { Name = "PlatformVersion", Kind = MemberKind.PropertyGet, Type = "String" },
            new MemberDescription { Name = "ComponentVersion", Kind = MemberKind.PropertyGet, Type = "String", Parameters = [Parameter("Name", "String", byVal: true)] },
            new MemberDescription { Name = "KeepSystemTheme", Kind = MemberKind.PropertyGet, Type = "Boolean" },
            new MemberDescription { Name = "KeepSystemTheme", Kind = MemberKind.PropertyLet, Parameters = [Parameter("Value", "Boolean", byVal: true)] },
        ],
    };

    // What VB6's designer sets on a root that VB6.OLB declares no member for, and that RD-VBA adds none for: VB6's documentation has each of a
    // UserControl's "not available at run time", and a UserControl's or a PropertyPage's place is its extender's Left and Top.
    private static readonly Dictionary<string, string[]> DesignerSettings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["UserControl"] = ["Alignable", "CanGetFocus", "ControlContainer", "DataBindingBehavior", "DataSourceBehavior", "DefaultCancel", "EditAtDesignTime",
            "ForwardFocus", "InvisibleAtRuntime", "Public", "ToolboxBitmap", "Windowless", "Left", "Top"],
        ["PropertyPage"] = ["Left", "Top"],
    };

    // The mark, in the one place every added member takes it.
    private static IEnumerable<MemberDescription> Added(IEnumerable<MemberDescription> members) => members.Select(member => member with { IsAddition = true });

    // The model's classes a class of VB6.OLB describes, as VB6's port map names them: VBControlExtender is the extender of every placed UserControl.
    private static IReadOnlyList<ComponentClass> ModelledAs(string name) =>
        string.Equals(name, "VBControlExtender", StringComparison.OrdinalIgnoreCase)
            ? [FullestExtender.Value]
            : FormsPortMap.VB6.TypeOf(name) is { Kind: TypePortKind.Class } port && ComponentClasses.ByTypeName(port.RDFormsName) is { } modelled ? [modelled] : [];

    // The extender of a UserControl whose settings give a placed control every extender member there is.
    private static readonly Lazy<ComponentClass> FullestExtender = new(() => UserControlClasses.Of(
        new FormDefinition(new ComponentInstance(ComponentClasses.UserControl, "UserControl1")
            .Set(P.InvisibleAtRuntime, false).Set(P.CanGetFocus, true).Set(P.ForwardFocus, false).Set(P.DefaultCancel, true).Set(P.Alignable, true)),
        "Project1"));

    // A property's accessors: those of a member of its name on another of VB6.OLB's classes, or a Property Get with a Property Let (or Set) of the
    // model's type. A property that shares only a name has the model's type: a ProgressBar's Value is a Double where a CommandButton's is a Boolean, its
    // Min and Max are Doubles where a scroll bar's are Integers, and an Orientation is not the Printer's.
    private static IEnumerable<MemberDescription> PropertyAccessors(PropertyDefinition property, bool readOnly, LibraryDescription exported)
    {
        if (SharedAccessors(property.Name, exported) is { } shared && property.ValueType != typeof(ControlOrientation) && property.ValueType != typeof(PanelOrientation)
            && (property.ValueType != typeof(double) || TypeOf(Primary(shared)) == "Single"))
            return shared.Where(accessor => !readOnly || accessor.Kind == MemberKind.PropertyGet).Select(accessor => accessor with { Name = property.Name, DispId = null });

        var type = TypeOf(property.ValueType);
        var get = new MemberDescription { Name = property.Name, Kind = MemberKind.PropertyGet, Type = type };
        // A margin is assigned as its text, or as one number.
        var assigned = property.ValueType == typeof(ControlMargin) ? "Variant" : type;
        return readOnly ? [get] : [get, new MemberDescription { Name = property.Name, Kind = MemberKind.PropertyLet, Parameters = [Parameter("Value", assigned, byVal: true)] }];
    }

    // The accessors of a property of the name on the first of VB6.OLB's classes that declares one, or null where none does.
    private static List<MemberDescription>? SharedAccessors(string name, LibraryDescription exported) =>
        exported.Classes.Select(declared => declared.Members.Where(member => member.Kind != MemberKind.Method
                && string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase)).ToList())
            .FirstOrDefault(accessors => accessors.Count > 0);

    // A method, or a property the window answers for, as code calls it. A property whose value the window types as a property of VB6.OLB
    // (ItemIcon's Picture) has that property's accessors and type, after its own parameters: VB6's Picture is a stdole.StdPicture that is
    // read, let and set. ItemsSource is set as well as let: it takes Nothing. A TreeView's SelectedItem, an object alone, is set. A container's
    // Controls is of RDForms' class, where a form of VB6.OLB gives its own As Object.
    private static IEnumerable<MemberDescription> MethodMembers(MethodDefinition method, LibraryDescription exported)
    {
        var parameters = method.Parameters.Select(parameter => Parameter(parameter.Name, parameter.TypeName, optional: parameter.IsOptional)).ToImmutableArray();
        if (method.Value is not { } value)
            return [new MemberDescription { Name = method.Name, Kind = MemberKind.Method, Type = method.ReturnType, Parameters = parameters }];

        if (SharedAccessors(value.TypeName, exported) is { } shared)
            return shared.Where(accessor => !method.IsReadOnly || accessor.Kind == MemberKind.PropertyGet).Select(accessor => accessor with
            {
                Name = method.Name,
                DispId = null,
                Description = null,
                Type = ReferenceEquals(method, Methods.Controls) ? value.TypeName : accessor.Type,
                Parameters = [.. parameters, .. accessor.Parameters],
            });

        var get = new MemberDescription { Name = method.Name, Kind = MemberKind.PropertyGet, Type = value.TypeName, Parameters = parameters };
        if (method.IsReadOnly)
            return [get];
        var let = new MemberDescription { Name = method.Name, Kind = MemberKind.PropertyLet, Parameters = [.. parameters, Parameter(value.Name, value.TypeName, byVal: true)] };
        if (ReferenceEquals(method, Methods.SelectedTreeItem))
            return [get, let with { Kind = MemberKind.PropertySet }];
        return ReferenceEquals(method, Methods.ItemsSource) ? [get, let, let with { Kind = MemberKind.PropertySet }] : [get, let];
    }

    private static ParameterDescription Parameter(string name, string type, bool byVal = false, bool optional = false) =>
        new() { Name = name, Type = type, IsByVal = byVal, IsOptional = optional };

    // The VB type of a model property's values, for an addition VB6.OLB has no member of the name of.
    private static string TypeOf(Type valueType) => valueType == typeof(bool?) ? "Variant" : (Nullable.GetUnderlyingType(valueType) ?? valueType) switch
    {
        var type when type == typeof(bool) => "Boolean",
        var type when type == typeof(byte) => "Byte",
        var type when type == typeof(short) => "Integer",
        var type when type == typeof(int) => "Long",
        var type when type == typeof(float) => "Single",
        var type when type == typeof(double) => "Double",
        var type when type == typeof(string) => "String",
        var type when type == typeof(FormColor) => "OLE_COLOR",
        // The model's enums whose values an fm enum has are typed as it, so one concept has one type on every class.
        var type when type == typeof(PictureSizeMode) => "fmPictureSizeMode",
        var type when type == typeof(PicturePosition) => "fmPicturePosition",
        var type when type == typeof(MatchEntry) => "fmMatchEntry",
        var type when type == typeof(ControlOrientation) || type == typeof(PanelOrientation) => "fmOrientation",
        var type when type == typeof(AnchorSides) => Anchors.Name,
        var type when type == typeof(DockSide) => Docks.Name,
        var type when type == typeof(ControlMargin) => MarginClass.Name,
        var type when type == typeof(FormTheme) => Themes.Name,
        var type when type.IsEnum => "Long",
        _ => "Variant",
    };
}
