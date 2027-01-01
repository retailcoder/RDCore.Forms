using System.Globalization;
using System.Text;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.Forms.Xaml;
using RDCore.SDK.Forms;
using RDCore.SDK.Workspace;
using RDCore.SDK.Workspace.Forms;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Import.MSForms;

/// <summary>
/// Reads a VBA UserForm, as the VBE exports it (its <c>.frm</c> text and its <c>.frx</c> companion), into a <see cref="FormDefinition"/>,
/// through <see cref="FormsPortMap.MSForms"/>.
/// </summary>
public static class MSFormsFormReader
{
    /// <summary>
    /// Reads a UserForm's text and its companion file.
    /// </summary>
    /// <param name="designerFile">The <c>.frm</c> file's text.</param>
    /// <param name="companion">The <c>.frx</c> file's bytes, or <see langword="null"/> when there is none.</param>
    /// <returns>The form, the module text, and what the import reports.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="designerFile"/> is <see langword="null"/>.</exception>
    public static MSFormsFormImport Read(string designerFile, byte[]? companion = null)
    {
        ArgumentNullException.ThrowIfNull(designerFile);
        return Import(designerFile, companion, FormDesignerReferenceOf(designerFile)?.FileName);
    }

    /// <summary>
    /// Reads a UserForm's text with its designer data, as <see cref="MSFormsReader.Read"/> read it from the form's companion file.
    /// </summary>
    /// <param name="designerFile">The <c>.frm</c> file's text.</param>
    /// <param name="design">The form's designer data.</param>
    /// <returns>The form, the module text, and what the import reports.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="designerFile"/> or <paramref name="design"/> is <see langword="null"/>.</exception>
    public static MSFormsFormImport Read(string designerFile, MSFormsDesign design)
    {
        ArgumentNullException.ThrowIfNull(designerFile);
        ArgumentNullException.ThrowIfNull(design);
        return Read(designerFile, design, FormXaml.NewFormat);
    }

    // The same, into a form of a given format.
    internal static MSFormsFormImport Read(string designerFile, MSFormsDesign design, FormFormat format) => Import(designerFile, (_, _) => design, format);

    /// <summary>
    /// Reads a UserForm's <c>.frm</c> file, and the companion file its <c>OleObjectBlob</c> cites from the same folder, its name
    /// compared without regard to case. A cited name that is a rooted path, or that holds a NUL, is not read.
    /// </summary>
    /// <param name="path">The <c>.frm</c> file's path.</param>
    /// <param name="encoding">
    /// The ANSI code page of a file that has no byte order mark and is not valid UTF-8; Windows-1252 when <see langword="null"/>.
    /// </param>
    /// <returns>The form, the module text, and what the import reports.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The file, or a companion file that was found, cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file, or a companion file that was found, cannot be accessed.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="ModuleFileText.Decode"/> refuses the code page of the encoding.</exception>
    public static MSFormsFormImport ReadFile(string path, Encoding? encoding = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        encoding ??= CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

        var fullPath = Path.GetFullPath(path);
        var text = VB6FormReader.TextOf(File.ReadAllBytes(fullPath), encoding);
        var cited = FormDesignerReferenceOf(text)?.FileName;
        if (cited is null)
        {
            return Import(text, null, null);
        }

        var (lookedFor, file) = VB6FormReader.FindCompanion(Path.GetDirectoryName(fullPath) ?? "", cited);
        return Import(text, file is null ? null : File.ReadAllBytes(file), lookedFor);
    }

    // The companion the text cites; none for a designer block that is not terminated, which the import reports.
    private static FormDesignerReference? FormDesignerReferenceOf(string text)
    {
        try
        {
            return FormDesigner.CompanionOf(text);
        }
        catch (FormDesignerFormatException)
        {
            return null;
        }
    }

    private static MSFormsFormImport Import(string text, byte[]? companion, string? companionName) =>
        Import(text, (formName, diagnostics) => ReadDesign(text, companion, companionName, formName, diagnostics), FormXaml.NewFormat);

    private static MSFormsDesign? ReadDesign(string text, byte[]? companion, string? companionName, string formName,
        MSFormsDiagnosticBag diagnostics)
    {
        if (companionName is null)
        {
            diagnostics.AddMessage(MSFormsImportDiagnosticKind.MissingCompanion, "MissingCompanionNotCited", formName, null, null, formName);
            return null;
        }

        if (companion is null)
        {
            diagnostics.Add(MSFormsImportDiagnosticKind.MissingCompanion, formName, null, formName, companionName);
            return null;
        }

        try
        {
            return MSFormsReader.Read(FormDesigner.StateOf(text, companion).Span);
        }
        catch (FormDesignerFormatException exception) when (exception.Problem is FormDesignerFormatProblem.MissingCompanion or FormDesignerFormatProblem.BlobOutOfRange)
        {
            diagnostics.Add(MSFormsImportDiagnosticKind.MissingCompanion, formName, null, formName, companionName);
        }
        catch (Exception exception) when (exception is FormDesignerFormatException or MSFormsFormatException)
        {
            diagnostics.Add(MSFormsImportDiagnosticKind.UnreadableDesignerData, formName, null, formName, exception.Message);
        }

        return null;
    }

    // The designer data is read once the designer block is known to be a UserForm's, so its diagnostics name the form.
    private static MSFormsFormImport Import(string text, Func<string, MSFormsDiagnosticBag, MSFormsDesign?> design, FormFormat format)
    {
        var diagnostics = new MSFormsDiagnosticBag();
        var lines = new DiagnosticBag();
        var file = DesignerFile.Parse(text, lines);
        if (file.Root is not { } root)
        {
            // a file with no designer block is module code throughout: its lines are not a designer's, so none is reported.
            diagnostics.Add(MSFormsImportDiagnosticKind.NoDesignerBlock, "", null);
            return new MSFormsFormImport(null, file.ModuleText, file.ModuleLine, diagnostics.Items);
        }

        foreach (var line in lines.Items)
        {
            diagnostics.AddMessage(MSFormsImportDiagnosticKind.MalformedLine, nameof(MSFormsImportDiagnosticKind.MalformedLine), root.Name,
                null, null, line.Line, line.Message);
        }

        // A control that sets nothing has its class's default, as in the former format, until the whole form is read.
        var importer = new Importer(diagnostics);
        var form = importer.Import(root, name => design(name, diagnostics));
        if (form is not null && format == FormFormat.V2026_1)
        {
            FormUpgrade.Apply(form, LegacyStack.LastOnTopInThreeLayers);
            importer.ListAsMade(form);
        }
        return new MSFormsFormImport(form, file.ModuleText, file.ModuleLine, diagnostics.Items);
    }

    private sealed class Importer(MSFormsDiagnosticBag diagnostics)
    {
        private static FormsPortMap Map => FormsPortMap.MSForms;

        private static readonly string[] ClientRectangle = ["ClientLeft", "ClientTop", "ClientWidth", "ClientHeight"];

        // The designer block's lines the reader reads into the form.
        private static readonly string[] BlockProperties = ["Caption", "StartUpPosition", "Tag", .. ClientRectangle];

        // Each control but the pages, which a UserForm's Controls has not, with its id; null where it is kept as text. The ids grow over the whole form, in the
        // order the controls were made in.
        private readonly List<(int Id, ComponentInstance? Control)> made = [];

        // A UserForm's Controls goes by the ids, whatever the stack and the containers say. Where the form's own order is another one, each control says its place.
        public void ListAsMade(FormDefinition form) =>
            FormUpgrade.ListAs(form, made.OrderBy(entry => entry.Id).Select(entry => entry.Control));

        public FormDefinition? Import(DesignerBlock rootBlock, Func<string, MSFormsDesign?> readDesign)
        {
            if (rootBlock.Name.Length == 0)
            {
                diagnostics.AddMessage(MSFormsImportDiagnosticKind.NotAUserForm, "NamelessForm", "", null, null);
                return null;
            }

            if (!Guid.TryParse(rootBlock.TypeName, out var designer) || designer != FormDesigner.MSFormsClassId)
            {
                diagnostics.Add(MSFormsImportDiagnosticKind.NotAUserForm, rootBlock.Name, null, rootBlock.TypeName);
                return null;
            }

            var rootClass = ComponentClasses.ByTypeName(Map.TypeOf("UserForm")!.RDFormsName)!;
            var root = new ComponentInstance(rootClass, rootBlock.Name);
            // A ported form looks as before: it is light, whatever the desktop's theme.
            root.Set(P.Theme, FormTheme.Light);
            ReadDesignerBlock(root, rootBlock);
            var form = new FormDefinition(root);

            if (readDesign(rootBlock.Name) is { } design)
            {
                PortProperties(root, "UserForm", design.Form.Properties);
                if (!root.IsSet(P.Width) && !root.IsSet(P.Height))
                {
                    // a .frm with no client rectangle: the form's inside size is its client area's.
                    SetLength(root, P.Width, design.Form.Properties, "InsideWidth");
                    SetLength(root, P.Height, design.Form.Properties, "InsideHeight");
                }

                foreach (var child in design.Form.Children)
                {
                    ImportControl(child, root);
                }
            }

            return form;
        }

        // The designer block's own properties: the caption, the client rectangle in twips (the .frm writes it so), the start-up position and
        // the tag.
        private void ReadDesignerBlock(ComponentInstance root, DesignerBlock block)
        {
            foreach (var property in block.Properties)
            {
                var literal = ValueLiteral.Parse(property.Value);
                var name = property.Name;
                var read = (name.ToLowerInvariant(), literal) switch
                {
                    ("caption", ValueLiteral.Text caption) => root.TryRead(P.Caption, caption.Value),
                    ("startupposition", ValueLiteral.Number { IsIntegral: true } position) =>
                        Enum.IsDefined((StartUpPosition)(int)position.Value) && root.TryRead(P.StartUpPosition, (StartUpPosition)(int)position.Value),
                    (_, ValueLiteral.Number twips) when Array.FindIndex(ClientRectangle, c => c.Equals(name, StringComparison.OrdinalIgnoreCase)) is >= 0 and var axis =>
                        root.TryRead(axis switch { 0 => P.Left, 1 => P.Top, 2 => P.Width, _ => P.Height }, Units.FromTwips(twips.Value)),
                    ("tag", ValueLiteral.Text tag) => root.TryRead(P.Tag, tag.Value),
                    ("oleobjectblob", _) => true,
                    _ => false,
                };

                if (read)
                {
                    continue;
                }

                if (BlockProperties.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    diagnostics.Add(MSFormsImportDiagnosticKind.InvalidValue, root.Name, name, root.Name, name, property.ValueWithoutComment);
                    Keep(root, name, property.Value);
                }
                else if (name.Equals("TypeInfoVer", StringComparison.OrdinalIgnoreCase) || name.Equals("ShowModal", StringComparison.OrdinalIgnoreCase))
                {
                    // the VBE's own, and what the port applies to the form's Show.
                    Keep(root, name, property.Value);
                }
                else
                {
                    KeepUnmodelled(root, name, property.Value, property.ValueWithoutComment);
                }
            }
        }

        private void ImportControl(MSFormsControl control, ComponentInstance container)
        {
            var legacyClass = control.Kind.ToString();
            if (ClassOf(control) is not { Kind: ComponentKind.Control } componentClass)
            {
                var typeName = control.Kind == MSFormsControlKind.Other
                    ? "{" + control.ClassId?.ToString().ToUpperInvariant() + "}"
                    : FormDesigner.MSFormsLibrary + "." + legacyClass;
                var held = control.DescendantsAndSelf().Count() - 1;
                diagnostics.AddMessage(MSFormsImportDiagnosticKind.UnmodelledClass, held == 0 ? "UnmodelledClassEmpty" : "UnmodelledClass",
                    control.Name, null, null, control.Name, typeName, held);
                container.UnmodelledContents.Add(new UnmodelledComponent(typeName, control.Name, container.Contents.Count, ""));
                made.Add((control.Id, null));
                return;
            }

            var instance = new ComponentInstance(componentClass, control.Name) { LegacyClass = legacyClass == FormsPortMap.TabStripClass ? legacyClass : null };
            instance.SetContainer(container);
            if (FormDefinition.IsStacked(instance))
                made.Add((control.Id, instance));
            if (control.Site is { } site)
            {
                PortSite(instance, legacyClass, site, control.Properties);
            }

            PortProperties(instance, legacyClass, control.Properties);
            foreach (var child in control.Children)
            {
                if (componentClass.IsContainer)
                {
                    ImportControl(child, instance);
                }
            }
        }

        // The RDForms class the port map gives the control's kind.
        private static ComponentClass? ClassOf(MSFormsControl control) =>
            control.Kind != MSFormsControlKind.Other && Map.TypeOf(control.Kind.ToString()) is { Kind: TypePortKind.Class } port
                ? ComponentClasses.ByTypeName(port.RDFormsName)
                : null;

        // What a parent stores about its control: its place, its flags, its texts, its data sources.
        private void PortSite(ComponentInstance instance, string legacyClass, MSFormsSite site, MSFormsProperties properties)
        {
            var component = instance.Name;
            SetIfChanged(instance, P.Left, Units.FromPoints(site.Left));
            SetIfChanged(instance, P.Top, Units.FromPoints(site.Top));

            // a page's Visible is its tab's, among its properties.
            if (!properties.TryGet<bool>("Visible", out _))
            {
                SetIfChanged(instance, P.Visible, site.Visible);
            }

            SetIfChanged(instance, P.TabStop, site.TabStop);
            if (site.TabIndex is >= 0 and <= short.MaxValue)
            {
                SetIfChanged(instance, P.TabIndex, (short)site.TabIndex);
            }

            SetIfChanged(instance, P.Tag, site.Tag);
            var tooltip = Map.MemberOf(legacyClass, "ControlTipText")?.RDFormsName ?? "ControlTipText";
            SetText(instance, tooltip, "ControlTipText", site.ControlTipText);
            SetFlag(instance, P.Default, site.Default);
            SetFlag(instance, P.Cancel, site.Cancel);
            if (site.HelpContextId != 0 && !(instance.Class.Has(P.HelpContextID) && instance.TryRead(P.HelpContextID, site.HelpContextId)))
            {
                KeepUnmodelled(instance, "HelpContextID", site.HelpContextId);
            }

            PortDataSource(instance, P.ControlSource, site.ControlSource, component);
            PortDataSource(instance, P.RowSource, site.RowSource, component);
        }

        // A data source is kept as text; nothing resolves it, so it is reported with the port's diagnostic.
        private void PortDataSource(ComponentInstance instance, PropertyDefinition<string> property, string source, string component)
        {
            if (source.Length == 0)
            {
                return;
            }

            if (!(instance.Class.Has(property) && instance.TryRead(property, source)))
            {
                instance.UnmodelledProperties.Add(new UnmodelledProperty(property.Name, source));
            }

            var port = PortDiagnostic.UnresolvedDataSource(source);
            diagnostics.AddMessage(MSFormsImportDiagnosticKind.UnresolvedDataSource, nameof(MSFormsImportDiagnosticKind.UnresolvedDataSource), component,
                property.Name, port, component, property.Name, port.MessageIn(CultureInfo.CurrentUICulture));
        }

        private void SetFlag(ComponentInstance instance, PropertyDefinition<bool> property, bool value)
        {
            if (instance.Class.Has(property))
            {
                SetIfChanged(instance, property, value);
            }
            else if (value)
            {
                KeepUnmodelled(instance, property.Name, value);
            }
        }

        private void SetText(ComponentInstance instance, string rdformsName, string legacyName, string value)
        {
            if (instance.Class.Property(rdformsName) is PropertyDefinition<string> property)
            {
                SetIfChanged(instance, property, value);
            }
            else if (value.Length > 0)
            {
                KeepUnmodelled(instance, legacyName, value);
            }
        }

        private static void SetIfChanged<T>(ComponentInstance instance, PropertyDefinition<T> property, T value)
        {
            if (instance.Class.Has(property) && !Equals(instance.Class.DefaultOf(property), value))
            {
                instance.TryRead(property, value);
            }
        }

        private static void SetLength(ComponentInstance instance, PropertyDefinition<double> property, MSFormsProperties properties, string name)
        {
            if (properties.TryGet<double>(name, out var points))
            {
                SetIfChanged(instance, property, Units.FromPoints(points));
            }
        }

        // Every property the control's structure has a value for, stored or the format's default, in the order of their names.
        private void PortProperties(ComponentInstance instance, string legacyClass, MSFormsProperties properties)
        {
            foreach (var name in properties.Names.Order(StringComparer.OrdinalIgnoreCase))
            {
                if (properties.TryGet(name, out var value))
                {
                    PortProperty(instance, legacyClass, name, value, properties.IsStored(name));
                }
            }

            PortCaption(instance, legacyClass, properties);
            PortColumns(instance, legacyClass, properties);

            // MSForms draws a SpecialEffect other than flat (0) where BorderStyle is None (0), as a new TextBox's: RDForms draws no edge where its
            // BorderStyle is None, so the control takes FixedSingle.
            var borderStyle = instance.Class.Has(P.InsideBorderStyle) ? P.InsideBorderStyle : P.BorderStyle;
            if (instance.Class.Has(borderStyle) && properties.TryGet<int>("SpecialEffect", out var effect) && effect != 0
                && properties.TryGet<int>("BorderStyle", out var border) && border == 0)
            {
                instance.TryRead(borderStyle, BorderStyle.FixedSingle);
            }

            // MSForms' CommandButton lays its picture out by its PicturePosition, 7 where its file has none: set, the port keeps that layout.
            if (instance.Class.Has(P.CommandButtonValue) && instance.Class.Has(P.PicturePosition) && !instance.IsSet(P.PicturePosition))
            {
                instance.TryRead(P.PicturePosition, instance.Class.DefaultOf(P.PicturePosition));
            }
        }

        private void PortProperty(ComponentInstance instance, string legacyClass, string name, object value, bool stored)
        {
            var component = instance.Name;
            switch (name.ToLowerInvariant())
            {
                // the caption takes its accelerator; a UserForm's caption is its designer block's.
                case "caption" or "accelerator":
                case "columncount" or "columnwidths" or "boundcolumn" or "textcolumn" when instance.Class.Has(P.ValueMember):
                case "insidewidth" or "insideheight" when legacyClass == "UserForm":
                    return;

                // the size of an off-screen buffer: RDForms draws with none, so there is nothing to port.
                case "drawbuffer":
                    return;

                // a page fills its MultiPage, so its size is the MultiPage's.
                case "width" or "height" when legacyClass == "Page":
                    return;

                case "tabs" when value is IReadOnlyList<MSFormsTab> tabs && legacyClass == FormsPortMap.TabStripClass:
                    PortTabs(instance, tabs);
                    return;

                case "zoom" when !IsNumber(value, 100):
                case "imemode" when !IsNumber(value, 0):
                    diagnostics.Add(MSFormsImportDiagnosticKind.NotImplemented, component, name, component, name, Text(value));
                    Keep(instance, name, value);
                    return;

                case "specialeffect":
                    PortSpecialEffect(instance, legacyClass, value, stored);
                    return;

                case "picturesizemode":
                    PortPictureSizeMode(instance, legacyClass, value, stored);
                    return;

                case "picture" or "mouseicon" when value is MSFormsPicture picture:
                    PortPicture(instance, name, picture);
                    return;
            }

            var member = Map.MemberOf(legacyClass, name);
            if (instance.Class.Property(member?.RDFormsName ?? name) is not { RunTimeOnly: false } definition)
            {
                KeepUnported(instance, legacyClass, name, value, stored);
                return;
            }

            var legacy = value;
            if (member?.Value is { } values)
            {
                var conversion = values.Convert(value);
                if (!conversion.IsConvertible)
                {
                    Invalid(instance, name, legacy);
                    return;
                }

                value = conversion.Value!;
            }

            if (!TryConvert(definition.ValueType, value, member?.Unit == PortUnit.Length, out var converted))
            {
                if (stored)
                {
                    Invalid(instance, name, legacy);
                }

                return;
            }

            if (!Equals(instance.Class.DefaultOf(definition), converted) && !instance.TryRead(definition, converted))
            {
                Invalid(instance, name, legacy);
            }
        }

        // MSForms' edge to RDForms' Appearance, where the class draws it; a Frame is drawn etched. A class with no Appearance reports only an edge its
        // form stores: a ToggleButton has the format's default sunken edge, though MSForms gives it no SpecialEffect.
        private void PortSpecialEffect(ComponentInstance instance, string legacyClass, object value, bool stored)
        {
            const int Flat = 0, Etched = 3;
            if (instance.Class.Has(P.Appearance) && value is int effect && MSFormsPortData.AppearanceOf(effect) is { } appearance
                && P.Appearance.AcceptsOn(instance, appearance))
            {
                SetIfChanged(instance, P.Appearance, appearance);
            }
            else if ((stored || instance.Class.Has(P.Appearance)) && (legacyClass == "Frame" ? value is not Etched : value is not Flat))
            {
                diagnostics.Add(MSFormsImportDiagnosticKind.ValueNotPorted, instance.Name, "SpecialEffect", instance.Name, "SpecialEffect", Text(value));
                Keep(instance, "SpecialEffect", value);
            }
        }

        // An Image's PictureSizeMode is RDForms' PictureSizeMode, whose values are MSForms'.
        private void PortPictureSizeMode(ComponentInstance instance, string legacyClass, object value, bool stored)
        {
            if (instance.Class.Has(P.PictureSizeMode) && value is int mode && Enum.IsDefined((PictureSizeMode)mode))
            {
                SetIfChanged(instance, P.PictureSizeMode, (PictureSizeMode)mode);
            }
            else if (instance.Class.Has(P.PictureSizeMode))
            {
                diagnostics.Add(MSFormsImportDiagnosticKind.ValueNotPorted, instance.Name, "PictureSizeMode", instance.Name, "PictureSizeMode", Text(value));
                Keep(instance, "PictureSizeMode", value);
            }
            else
            {
                KeepUnported(instance, legacyClass, "PictureSizeMode", value, stored);
            }
        }

        // A list's columns, from the four properties that say them. A number that RDForms has no equivalent of is kept as text and reported: a
        // BoundColumn or a TextColumn of 0, the row's index, and a ColumnCount of -1, as many columns as the rows have.
        private void PortColumns(ComponentInstance instance, string legacyClass, MSFormsProperties properties)
        {
            if (!instance.Class.Has(P.ValueMember))
                return;

            int NumberOf(string name, int otherwise) =>
                properties.TryGet(name, out var value) && value is IConvertible and not string ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : otherwise;
            var widths = properties.TryGet("ColumnWidths", out var stored) && stored is IReadOnlyList<double> points ? points : [];
            var columns = new MSFormsColumns
            {
                Count = Math.Max(-1, NumberOf("ColumnCount", 1)),
                Widths = [.. widths.Select(width => width < 0 ? (double?)null : width)],
                Bound = Math.Max(0, NumberOf("BoundColumn", 1)),
                Text = Math.Max(-1, NumberOf("TextColumn", -1)),
            };
            columns.ApplyTo(instance);
            if (columns.Count == -1)
                KeepUnported(instance, legacyClass, "ColumnCount", -1, stored: true);
            if (columns.Bound == 0)
                KeepUnported(instance, legacyClass, "BoundColumn", 0, stored: true);
            if (columns.Text == 0)
                KeepUnported(instance, legacyClass, "TextColumn", 0, stored: true);
        }

        // A property of a control or of the form's data that its RDForms class does not have. It is reported where MSForms declares it,
        // for the class or for Control, and its value is not the designer's default, stored or not: the file's default is not always the
        // designer's, as a ComboBox's MatchEntry. A name with no known default is reported when stored. The designer stores a logical size of
        // 0 x 0: a scroll size the data does not store is the file format's 4000 x 3000 HIMETRIC, which no sample shows a designer leaving,
        // so it is not reported.
        private void KeepUnported(ComponentInstance instance, string legacyClass, string name, object value, bool stored)
        {
            var declared = RDFormsLibraries.DeclaresProperty(RDFormsLibraries.MSForms, legacyClass, name)
                || RDFormsLibraries.DeclaresProperty(RDFormsLibraries.MSForms, FormsPortMap.ExtenderClass, name);
            var isSet = MSFormsDesignerDefaults.IsDefault(legacyClass, name, value) is { } isDefault
                ? !isDefault && (stored || name is not ("ScrollWidth" or "ScrollHeight"))
                : stored;
            if (declared && isSet)
            {
                KeepUnmodelled(instance, name, value);
            }
            else if (stored)
            {
                Keep(instance, name, value);
            }
        }

        private void PortPicture(ComponentInstance instance, string name, MSFormsPicture picture)
        {
            var component = instance.Name;
            var bytes = picture.Data.ToArray();
            if (instance.Class.Property(name) is not PropertyDefinition<byte[]?> definition)
            {
                KeepUnmodelled(instance, name, picture);
                return;
            }

            // a CheckBox or an OptionButton shows a picture as a graphical button only, which MSForms' are not.
            if (definition == P.Picture && instance.Class.Has(P.ButtonStyle) && !instance.Class.Has(P.CommandButtonValue))
            {
                diagnostics.Add(MSFormsImportDiagnosticKind.ValueNotPorted, component, name, component, name, Text(picture));
                Keep(instance, name, picture);
                return;
            }

            if (FormPictures.Inspect(bytes, out _) is not null || !instance.TryRead(definition, bytes))
            {
                Invalid(instance, name, picture);
                return;
            }

            if (picture.Format is MSFormsPictureFormat.Metafile or MSFormsPictureFormat.EnhancedMetafile)
            {
                diagnostics.Add(MSFormsImportDiagnosticKind.MetafilePicture, component, name, component, name);
            }

            // a CommandButton shows its picture when it is graphical; MSForms' always shows it.
            if (definition == P.Picture && instance.Class.Has(P.CommandButtonValue) && instance.Class.Has(P.ButtonStyle))
            {
                instance.TryRead(P.ButtonStyle, ButtonStyle.Graphical);
            }
        }

        // MSForms' caption is literal and its access key a property: RDForms' caption doubles a literal & and marks the key with one.
        private void PortCaption(ComponentInstance instance, string legacyClass, MSFormsProperties properties)
        {
            if (legacyClass == "UserForm" || !properties.TryGet<string>("Caption", out var caption))
            {
                return;
            }

            var key = properties.TryGet<char>("Accelerator", out var accelerator) ? accelerator : '\0';
            var withKey = Map.MemberOf(legacyClass, "Accelerator")?.RDFormsName == "Caption" ? key : '\0';
            var (ported, found) = WithAccessKey(caption, withKey);
            if (withKey != '\0' && !found)
            {
                diagnostics.Add(MSFormsImportDiagnosticKind.AcceleratorNotInCaption, instance.Name, "Accelerator", instance.Name, Text(key));
            }

            if (instance.Class.Has(P.Caption))
            {
                SetIfChanged(instance, P.Caption, ported);
            }
            else if (caption.Length > 0)
            {
                KeepUnmodelled(instance, "Caption", caption);
            }

            if (key != '\0' && (withKey == '\0' || !instance.Class.Has(P.Caption)))
            {
                KeepUnmodelled(instance, "Accelerator", key);
            }
        }

        // A TabStrip's tabs, in their order, as the pages of the MultiPage it is read as: each caption takes its accelerator, as a control's does. They hold
        // nothing, and a UserForm's Controls has none of them.
        private void PortTabs(ComponentInstance instance, IReadOnlyList<MSFormsTab> tabs)
        {
            foreach (var tab in tabs)
            {
                var (caption, found) = WithAccessKey(tab.Caption, tab.Accelerator);
                if (tab.Accelerator != '\0' && !found)
                {
                    diagnostics.Add(MSFormsImportDiagnosticKind.AcceleratorNotInCaption, instance.Name, "Tabs", tab.Name, Text(tab.Accelerator));
                }

                var name = string.IsNullOrWhiteSpace(tab.Name) ? FreeName() : tab.Name;
                var page = new ComponentInstance(ComponentClasses.Page, name) { LegacyClass = FormsPortMap.TabClass };
                page.SetContainer(instance);
                SetIfChanged(page, P.Caption, caption);
                SetIfChanged(page, P.ToolTipText, tab.ControlTipText);
                SetIfChanged(page, P.Enabled, tab.Enabled);
                SetIfChanged(page, P.Visible, tab.Visible);
                SetIfChanged(page, P.Tag, tab.Tag);
            }

            // A component of a form has a name, which a tab can do without.
            string FreeName() => Enumerable.Range(1, tabs.Count + 1).Select(number => "Tab" + number.ToString(CultureInfo.InvariantCulture))
                .First(free => !tabs.Any(tab => string.Equals(tab.Name, free, StringComparison.OrdinalIgnoreCase))
                    && !instance.Contents.Any(page => string.Equals(page.Name, free, StringComparison.OrdinalIgnoreCase)));
        }

        private static (string Caption, bool Found) WithAccessKey(string caption, char key)
        {
            var builder = new StringBuilder(caption.Length + 2);
            var found = false;
            foreach (var character in caption)
            {
                if (character == '&')
                {
                    builder.Append("&&");
                    continue;
                }

                if (!found && key != '\0' && char.ToUpperInvariant(character) == char.ToUpperInvariant(key))
                {
                    builder.Append('&');
                    found = true;
                }

                builder.Append(character);
            }

            return (builder.ToString(), found);
        }

        private static bool IsNumber(object value, long number) =>
            value is int or uint or short or ushort or byte or long && Convert.ToInt64(value, CultureInfo.InvariantCulture) == number;

        private void Invalid(ComponentInstance instance, string name, object value)
        {
            diagnostics.Add(MSFormsImportDiagnosticKind.InvalidValue, instance.Name, name, instance.Name, name, Text(value));
            Keep(instance, name, value);
        }

        // Keeps a property RDForms does not have, and reports it, once for the form or the control. written is the value as the message
        // says it, where that is not the text kept.
        private void KeepUnmodelled(ComponentInstance instance, string name, object value, string? written = null)
        {
            if (!instance.UnmodelledProperties.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                diagnostics.Add(MSFormsImportDiagnosticKind.UnmodelledProperty, instance.Name, name, instance.Name, name, written ?? Text(value));
            }

            Keep(instance, name, value);
        }

        private static void Keep(ComponentInstance instance, string name, object value) =>
            instance.UnmodelledProperties.Add(new UnmodelledProperty(name, Text(value)));

        // An MSForms value as the model's property type holds it; a length from points to DIP.
        private static bool TryConvert(Type type, object value, bool isLength, out object? converted)
        {
            // A CheckBox's or a ToggleButton's stored Value of any other text is Null: a success with no value, which only a bool? holds.
            if (type == typeof(bool?) && value is string and not ("1" or "0" or ""))
            {
                converted = null;
                return true;
            }

            converted = (type, value) switch
            {
                _ when type == typeof(double) && value is double length => isLength ? Units.FromPoints(length) : length,
                _ when type == typeof(bool) || type == typeof(bool?) => value switch
                {
                    bool flag => flag,
                    // a Value, as the form stores it.
                    string text => text switch { "1" => true, "0" or "" => false, _ => null },
                    _ => null,
                },
                _ when type == typeof(string) && value is string text => text,
                _ when type == typeof(string) && value is char character => character == '\0' ? "" : character.ToString(),
                _ when type == typeof(short) && value is int number and >= short.MinValue and <= short.MaxValue => (short)number,
                _ when type == typeof(int) && value is int number => number,
                _ when type.IsEnum && value is int number && Enum.IsDefined(type, Enum.ToObject(type, number)) => Enum.ToObject(type, number),
                _ when type == typeof(FormColor) && value is uint ole && FormColor.TryFromOle(unchecked((int)ole), out var color) => color,
                _ when type == typeof(FormFont) && value is MSFormsFont font => FontOf(font),
                _ => null,
            };

            return converted is not null;
        }

        private static FormFont FontOf(MSFormsFont font) =>
            new(font.Name, font.Size, font.Weight is > 0 and <= 1000 ? font.Weight : font.Bold ? FormFont.BoldWeight : FormFont.NormalWeight,
                font.Italic, font.Underline, font.Strikeout, font.Charset is >= 0 and <= 255 ? font.Charset : 0);

        // A value as an UnmodelledProperty or a message writes it.
        private static string Text(object? value) => value switch
        {
            null => "",
            string text => text,
            char character => character == '\0' ? "" : character.ToString(),
            bool flag => flag ? "True" : "False",
            uint ole => string.Create(CultureInfo.InvariantCulture, $"&H{ole:X8}&"),
            MSFormsFont font => string.Create(CultureInfo.InvariantCulture, $"{font.Name} {font.Size}"),
            MSFormsPicture picture => string.Create(CultureInfo.InvariantCulture, $"{picture.Format} ({picture.Data.Length} bytes)"),
            System.Collections.ICollection items => string.Create(CultureInfo.InvariantCulture, $"({items.Count})"),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };
    }
}

/// <summary>
/// What an <see cref="MSFormsFormReader"/> read from a UserForm.
/// </summary>
public sealed class MSFormsFormImport
{
    internal MSFormsFormImport(FormDefinition? form, string moduleText, int moduleLine, IReadOnlyList<MSFormsImportDiagnostic> diagnostics)
    {
        Form = form;
        ModuleText = moduleText;
        ModuleLine = moduleLine;
        Diagnostics = diagnostics;
    }

    /// <summary>
    /// The form, an <c>RDForms.Form</c>, or <see langword="null"/> when the file holds no UserForm; <see cref="Diagnostics"/> then says why.
    /// </summary>
    public FormDefinition? Form { get; }

    /// <summary>
    /// The part of the file after the designer block: its <c>Attribute</c> lines and its code, with the file's own line endings.
    /// </summary>
    public string ModuleText { get; }

    /// <summary>
    /// The 1-based line of the file that <see cref="ModuleText"/> starts on.
    /// </summary>
    public int ModuleLine { get; }

    /// <summary>
    /// What the import reports: the form's own, then its controls' in the order the form stores them, depth first.
    /// </summary>
    public IReadOnlyList<MSFormsImportDiagnostic> Diagnostics { get; }
}
