using System.Globalization;
using System.IO.Abstractions;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Design;

/// <summary>
/// A form as a designer shows it: drawn from its document, with nothing running.
/// </summary>
/// <remarks>
/// <para>
/// It draws with the application of its process, which a process with no screen starts as
/// <c>RDFormsApplication.Configure().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting()</c>.
/// Every member is called on the UI thread.
/// </para>
/// <para>
/// It differs from a running form on purpose: a hidden control shows, a control with no look of its own is a named box, any page can be shown,
/// captions underline their access keys, panels have an outline and show their cells and their padding, and no event, timer or file list reaches
/// the program or the machine.
/// </para>
/// </remarks>
public sealed partial class DesignForm : IDisposable
{
    private const double BoxWidth = 80;
    private const double BoxHeight = 32;

    private readonly Func<ComponentInstance, IFileSystem, Control?> make;
    private readonly EmptyFileSystem fileSystem = new();
    private readonly Canvas surface = new();
    private readonly Window window;
    // The pages ShowPage chose, each with what the text selected then: the choice holds until the text changes its own.
    private readonly Dictionary<DesignControl, (int Page, int Text)> chosen = [];
    // What the view's controls stand for, and why a box stands for one that could not be made.
    private readonly Dictionary<Control, ComponentInstance> components = [];
    private readonly Dictionary<Control, UnmodelledComponent> unmodelled = [];
    private readonly Dictionary<ComponentInstance, string> failures = new(ReferenceEqualityComparer.Instance);
    // Where each of the form's components is in the picture, and what a designer calls its panels without a name.
    private readonly Dictionary<ComponentInstance, DesignPlace> placeOf = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ComponentInstance, DesignControl> panels = new(ReferenceEqualityComparer.Instance);
    // The canvas of each container that has a name, and the part of it that shows.
    private readonly Dictionary<ComponentInstance, (Point Corner, Rect Client)> canvases = new(ReferenceEqualityComparer.Instance);
    // The lines drawn for the panels: under the controls of a container, and over them.
    private readonly List<(ComponentInstance Container, PanelLines Under, PanelLines Over)> lines = [];
    // What each of the places after the form's is drawn by, back to front as they are: its control, which a panel without a name has none of, and its component,
    // which an element the model cannot hold has none of.
    private readonly List<(Control? Control, ComponentInstance? Component)> layers = [];
    private DockPanel? root;
    private RDFormsFormView? view;
    // The picture of the form as it is now, once it was drawn.
    private DesignPicture? drawn;
    private bool disposed;
    // Whether the text shown names picture files, or was read without them, so that it is not known.
    private bool mayNamePictureFiles;
    // Whether the editor is in a dark theme.
    private bool isDark;

    /// <summary>
    /// Creates a design form that shows nothing yet.
    /// </summary>
    public DesignForm()
        : this(RDFormsControls.Create)
    {
    }

    internal DesignForm(Func<ComponentInstance, IFileSystem, Control?> make)
    {
        Dispatcher.UIThread.VerifyAccess();
        this.make = make;
        window = new Window { Content = surface, Width = 1, Height = 1, RequestedThemeVariant = ThemeVariant.Light };
        // All are inherited by all the window holds, and set before it holds anything.
        window.SetValue(ComponentBinding.IsDesignedProperty, true);
        // a running form shows its access keys as Alt is pressed; a designer shows them all the time.
        window.SetValue(AccessText.ShowAccessKeyProperty, true);
        RDFormsControl.SetTimeProvider(window, new StoppedClock());
        window.Show();
    }

    /// <summary>
    /// Where the form and each of its controls are in its picture: the form first, then the controls as they are drawn, back to front, a
    /// container before what it holds, a panel without a name included. Empty before a first form.
    /// </summary>
    public IReadOnlyList<DesignPlace> Places { get; private set; } = [];

    /// <summary>
    /// Whether the editor that shows the picture is in a dark theme: <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    /// A form whose <c>Theme</c> is <see cref="FormTheme.System"/> is drawn in the editor's theme. Any other form is drawn as a running program shows
    /// it. Setting it draws the form again.
    /// </remarks>
    public bool IsDark
    {
        get => isDark;
        set
        {
            Check();
            if (value == isDark)
                return;
            isDark = value;
            if (view is not null)
                Layout();
        }
    }

    /// <summary>
    /// Shows a document. Where it holds no form, the last one stays.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <returns>What the reader made of the text: its form, which this object never changes, and its diagnostics.</returns>
    public FormXamlRead Read(string document) => Read(document, null);

    /// <summary>
    /// Shows a document, with the pictures of the files it names. Where it holds no form, the last one stays.
    /// </summary>
    /// <remarks>
    /// The files are asked for when the text is not the one shown, and not for a drag, a drop or a picture drawn at another scale.
    /// <see cref="ForgetPictureFiles"/> has them asked for again for the same text.
    /// </remarks>
    /// <param name="document">The document's text.</param>
    /// <param name="pictures">Gives the picture of each file that the document names by its path; <see langword="null"/> leaves them out.</param>
    /// <returns>What the reader made of the text: its form, which this object never changes, and its diagnostics.</returns>
    public FormXamlRead Read(string document, FormPictureOpener? pictures)
    {
        Check();
        if (shownRead is not null && document == text)
            return shownRead;
        var mayNameFiles = pictures is null;
        var read = pictures is null ? FormXaml.Read(document) : FormXaml.Read(document, Open);
        if (read.Form is not { } form)
        {
            shownRead = null;
            return read;
        }

        // A view puts the items of its sorted lists in order: the form to compare with has them so, and the one that was read stays as it is.
        if (ListOrder.OutOfOrder(form).Any())
        {
            form = form.Copy();
            ListOrder.Sort(form);
        }

        (text, shownRead, source, slots) = (document, null, null, null);
        mayNamePictureFiles = mayNameFiles;
        try
        {
            if (!TryFollow(form))
            {
                // the controls write to their component, so they are given a copy.
                last = null;
                Show(form.Copy());
                last = form.Copy();
            }
        }
        catch
        {
            // Nothing is asked of a text that could not be shown.
            text = null;
            throw;
        }
        return shownRead = read;

        byte[]? Open(string path, out string? problem)
        {
            mayNameFiles = true;
            return pictures!(path, out problem);
        }
    }

    /// <summary>
    /// Has the next <see cref="Read(string, FormPictureOpener)"/> ask for the picture files again, where its document is the one shown.
    /// </summary>
    /// <remarks>
    /// A host calls it when a picture file was changed, added or deleted, then reads the document and draws the form. Until that reading, the form stays as it
    /// is and its edits are answered. The reading returns the diagnostics of the files as they are then. The pages that <see cref="ShowPage"/> chose stay, and
    /// where every picture is the same, so does the picture that <see cref="Draw"/> gave. It has no effect where the document names no picture file.
    /// </remarks>
    public void ForgetPictureFiles()
    {
        Check();
        if (mayNamePictureFiles)
            shownRead = null;
    }

    /// <summary>
    /// Shows a page of a MultiPage. The document doesn't change.
    /// </summary>
    /// <param name="name">The MultiPage's name.</param>
    /// <param name="index">Its index in its control array, or <see langword="null"/>.</param>
    /// <param name="page">The page, from 0.</param>
    /// <returns><see langword="false"/> where the form has no such MultiPage or page.</returns>
    public bool ShowPage(string name, int? index, int page)
    {
        Check();
        if (view?.Form.Find(name, index) is not { } component || !ReferenceEquals(component.Class, ComponentClasses.MultiPage)
            || page < 0 || page >= component.Contents.Count)
            return false;

        var key = new DesignControl(component.Name, component.Index);
        chosen[key] = (page, chosen.TryGetValue(key, out var before) ? before.Text : component.Get(P.SelectedIndex));
        if (component.Get(P.SelectedIndex) != page)
        {
            component.Set(P.SelectedIndex, page);
            Layout();
        }
        return true;
    }

    /// <summary>
    /// The picture of the whole form, its menu bar included.
    /// </summary>
    /// <param name="scale">The pixels of one device-independent pixel: 1.5 is a screen at 150 %.</param>
    /// <returns>The picture, or <see langword="null"/> before a first form.</returns>
    public DesignPicture? Draw(double scale = 1)
    {
        Check();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        if (root is null)
            return null;
        if (drawn?.Scale == scale)
            return drawn;

        Pump();
        return drawn = Render(scale, null);
    }

    /// <summary>
    /// The picture of a container without the controls in it, over which a designer can show them elsewhere.
    /// </summary>
    /// <remarks>
    /// It covers the container's <see cref="DesignPlace.Client"/>, or the form's <see cref="DesignPlace.Bounds"/>, and its pixels are those of <see cref="Draw"/>
    /// at the same scale: what is behind the container shows through it, and its own cells and padding have their lines. What is drawn over the container is left
    /// out too. The picture of the whole form stays as it is.
    /// </remarks>
    /// <param name="container">The container; <see langword="null"/> for the form.</param>
    /// <param name="page">The page of a MultiPage, from 0; <see langword="null"/> for the one that shows.</param>
    /// <param name="scale">The pixels of one device-independent pixel: 1.5 is a screen at 150 %.</param>
    /// <returns>The picture, or <see langword="null"/> where the form has no such container, or the picture shows none of it.</returns>
    public DesignPicture? DrawContainer(DesignControl? container, int? page, double scale = 1)
    {
        Check();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        if (root is null || text is null || !Source.TryFind(container is null ? [] : [container], out var found, out _))
            return null;
        var held = Slots[found[0]];
        if (!placeOf.TryGetValue(held, out var place) || !place.IsShown || (container is null ? place.Bounds : place.Client) is not { Width: > 0, Height: > 0 } area)
            return null;
        if (ReferenceEquals(held.Class, ComponentClasses.MultiPage) && (place.SelectedPage is null || (page ?? place.SelectedPage) != place.SelectedPage))
            return null;

        if (drawn is null)
            Pump();
        var above = layers.Skip(layers.FindIndex(layer => ReferenceEquals(layer.Component, held)) + 1).ToList();
        var panels = above.Select(layer => layer.Component).OfType<ComponentInstance>().ToHashSet<ComponentInstance>(ReferenceEqualityComparer.Instance);
        var hidden = new List<IDisposable?>();
        try
        {
            // What has no opacity is not drawn, and keeps its place. An animation's value goes over the control's own, which is there again once it is disposed.
            foreach (var (control, _) in above)
                hidden.Add(control?.SetValue(Visual.OpacityProperty, 0, BindingPriority.Animation));
            foreach (var (_, under, over) in lines)
                under.LeftOut = over.LeftOut = panels;
            return Render(scale, area);
        }
        finally
        {
            foreach (var (_, under, over) in lines)
                under.LeftOut = over.LeftOut = null;
            hidden.ForEach(control => control?.Dispose());
        }
    }

    // The form as it is laid out, or the part of it in an area: the pixels of the whole picture nearest to it, one at least.
    private DesignPicture Render(double scale, Rect? area)
    {
        var size = new PixelSize(Math.Max(1, (int)Math.Ceiling(root!.Bounds.Width * scale)), Math.Max(1, (int)Math.Ceiling(root.Bounds.Height * scale)));
        using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        bitmap.Render(root);
        var part = new PixelRect(size);
        if (area is { } shown)
        {
            var (left, top) = (Math.Clamp(Pixel(shown.X), 0, size.Width - 1), Math.Clamp(Pixel(shown.Y), 0, size.Height - 1));
            part = new PixelRect(left, top, Math.Clamp(Pixel(shown.Right) - left, 1, size.Width - left), Math.Clamp(Pixel(shown.Bottom) - top, 1, size.Height - top));
        }

        var stride = part.Width * 4;
        var pixels = new byte[stride * part.Height];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(part, pinned.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            pinned.Free();
        }
        if (bitmap.Format == PixelFormats.Rgba8888)
            for (var at = 0; at < pixels.Length; at += 4)
                (pixels[at], pixels[at + 2]) = (pixels[at + 2], pixels[at]);
        return new DesignPicture(part.Width, part.Height, scale, pixels);

        int Pixel(double at) => (int)Math.Round(at * scale, MidpointRounding.AwayFromZero);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (disposed)
            return;
        Dispatcher.UIThread.VerifyAccess();
        disposed = true;
        surface.Children.Clear();
        window.Close();
        view = null;
        root = null;
        last = null;
        drawn = null;
        (text, shownRead, source, slots) = (null, null, null, null);
        placeOf.Clear();
        layers.Clear();
        canvases.Clear();
        panels.Clear();
        Places = [];
    }

    // What the picture is drawn from, or null before a first form.
    internal Control? Picture => root;

    private void Check()
    {
        Dispatcher.UIThread.VerifyAccess();
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private void Show(FormDefinition form)
    {
        Rebuilds++;
        components.Clear();
        unmodelled.Clear();
        failures.Clear();
        lines.Clear();
        // The picture shows hidden controls, which take their room in it. The view made next finds this layout and makes none.
        _ = FormLayout.Of(form, ContainerInside.Of, showsHidden: true);
        var shown = new RDFormsFormView(form, fileSystem, Make);
        var menu = new RDFormsMenuBar(form.Root);
        DockPanel.SetDock(menu, Dock.Top);
        var panel = new DockPanel();
        panel.Children.Add(menu);
        panel.Children.Add(new RDFormsScroller(form.Root, shown, shown, followsSize: true));
        // text is smoothed in greys, whatever the machine's own setting.
        TextOptions.SetTextRenderingMode(panel, TextRenderingMode.Antialias);
        foreach (var component in form.Components)
        {
            component.PropertyChanged += OnPropertyChanged;
            if (shown.ControlOf(component) is { } control)
                components[control] = component;
        }
        AddUnmodelled(form.Root, shown);
        foreach (var (control, component) in components)
            if (control is IRDFormsContainer container)
                AddUnmodelled(component, container.ChildHost);
        AddLines(form.Root, shown);
        foreach (var (control, component) in components)
            if (control is IRDFormsContainer container)
                AddLines(component, container.ChildHost);

        view = shown;
        root = panel;
        surface.Children.Clear();
        surface.Children.Add(panel);

        foreach (var (key, (page, text)) in chosen.ToArray())
        {
            if (form.Find(key.Name, key.Index) is { } held && ReferenceEquals(held.Class, ComponentClasses.MultiPage)
                && held.Get(P.SelectedIndex) == text && page < held.Contents.Count)
                held.Set(P.SelectedIndex, page);
            else
                chosen.Remove(key);
        }
        Layout();
    }

    private Control? Make(ComponentInstance component)
    {
        if (component.Class.Kind == ComponentKind.Menu)
            return null;
        try
        {
            // a Timer's control draws nothing, and an ImageList and a CommonDialog have none.
            if (!ReferenceEquals(component.Class, ComponentClasses.Timer) && make(component, fileSystem) is { } control)
                return control;
        }
        catch (Exception exception)
        {
            failures[component] = exception.Message;
        }

        var box = RDFormsUserControl.Placeholder(failures.ContainsKey(component) ? component.Name : component.Class.ClassName);
        var origin = FormLayout.OriginOf(component);
        if (component.Class.Has(P.Left))
            Canvas.SetLeft(box, component.Get(P.Left) + origin.X);
        if (component.Class.Has(P.Top))
            Canvas.SetTop(box, component.Get(P.Top) + origin.Y);
        if (component.Class.Has(P.Left) && component.Class.Has(P.Top))
            ComponentBinding.CutOff(box, component, component.Get(P.Left) + origin.X, component.Get(P.Top) + origin.Y);
        if (failures.ContainsKey(component))
        {
            box.Width = component.Class.Has(P.Width) ? component.Get(P.Width) : BoxWidth;
            box.Height = component.Class.Has(P.Height) ? component.Get(P.Height) : BoxHeight;
        }
        return box;
    }

    // A box for each element the model cannot hold, where its text says.
    private void AddUnmodelled(ComponentInstance container, Canvas host)
    {
        foreach (var held in container.UnmodelledContents)
        {
            XElement? element = null;
            try
            {
                element = XElement.Parse(held.Text);
            }
            catch (XmlException)
            {
                // the text of an imported form, or of an element kept by its value.
            }

            var type = held.TypeName[(held.TypeName.LastIndexOf('}') + 1)..];
            // a property element, such as Label.Foo, is not a control; neither is an imported "Library.Class" with no name.
            if (held.Name.Length == 0 && type.Contains('.'))
                continue;
            var box = RDFormsUserControl.Placeholder(held.Name.Length > 0 ? held.Name : type);
            Canvas.SetLeft(box, Number(element, "Left", 0));
            Canvas.SetTop(box, Number(element, "Top", 0));
            box.Width = Number(element, "Width", BoxWidth);
            box.Height = Number(element, "Height", BoxHeight);
            host.Children.Add(box);
            unmodelled[box] = held with { TypeName = type };
        }

        static double Number(XElement? element, string name, double otherwise) =>
            double.TryParse((string?)element?.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value) && value >= 0 ? value : otherwise;
    }

    private void AddLines(ComponentInstance container, Canvas host)
    {
        if (!ComponentClasses.IsPanel(container.Class) && container.OwnArea is null && !container.Arranged.Any(held => ComponentClasses.IsPanel(held.Class)))
            return;
        var (under, over) = (new PanelLines { ZIndex = int.MinValue }, new PanelLines { ZIndex = int.MaxValue });
        host.Children.Add(under);
        host.Children.Add(over);
        lines.Add((container, under, over));
    }

    // The lines of a container's own cells and padding, of its panels, and of the cells and padding of those without a name, which are drawn on it. A panel
    // with a name draws its own outline, over its BackColor.
    private static void ShowLines(ComponentInstance container, PanelLines under, PanelLines over)
    {
        List<PanelLines.Box> below = [], above = [];
        if (ComponentClasses.IsPanel(container.Class))
            below.Add(new(new Rect(0, 0, container.Get(P.Width), container.Get(P.Height)), null, null));
        AddInside(container, null);
        AddPanels(container);
        under.Boxes = below;
        over.Boxes = above;

        void AddPanels(ComponentInstance holder)
        {
            foreach (var panel in holder.Arranged.Where(held => ComponentClasses.IsPanel(held.Class)))
            {
                var area = FormLayout.AreaDrawn(panel);
                var seen = DesignSlots.Seen(area, isEmpty: panel.Arranged.Count == 0);
                Rect? shown = FormLayout.ShownOf(panel) is { } around ? ToRect(around) : null;
                // What is drawn larger than it is goes over the controls.
                if (seen != area)
                    above.Add(new(ToRect(seen), shown, panel));
                else if (panel.IsUnnamed)
                    below.Add(new(ToRect(area), shown, panel));
                if (!panel.IsUnnamed)
                    continue;
                AddInside(panel, ToRect(FormLayout.ShownIn(panel)));
                AddPanels(panel);
            }
        }

        void AddInside(ComponentInstance holder, Rect? shown)
        {
            var of = ReferenceEquals(holder, container) ? null : holder;
            var arranger = ComponentClasses.IsPanel(holder.Class) ? holder : holder.OwnArea;
            var inside = FormLayout.InsideOf(holder);
            if (arranger is not null && arranger.Get(P.Padding) != default)
                below.Add(new(ToRect(inside), shown, of));
            var (cells, within) = (FormLayout.CellsOf(holder), FormLayout.CellAreaOf(holder));
            var used = UsedCellsOf(holder);
            for (var i = 0; i < cells.Count; i++)
            {
                var cell = ToRect(cells[i]);
                // The line between two cells is the last pixel of the first one, which a control held to the left and the top leaves free.
                if (cell.X > inside.X)
                    below.Add(new(new Rect(cell.X - 1, cell.Y, 1, cell.Height), shown, of));
                if (cell.Y > inside.Y)
                    below.Add(new(new Rect(cell.X, cell.Y - 1, cell.Width, 1), shown, of));
                if (DesignSlots.Seen(cells[i], !used.Contains(i), within) is var seen && seen != cells[i])
                    above.Add(new(ToRect(seen), shown, of));
            }
        }
    }

    // Lays the form out, with what the controls post as they are laid out, and finds the places.
    private void Pump()
    {
        for (var pass = 0; pass < 2; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private void Layout()
    {
        drawn = null;
        // The window has the form's variant, which its menu bar takes too; where the form follows the desktop, the editor's.
        window.RequestedThemeVariant = view!.Variant ?? (isDark ? ThemeVariant.Dark : ThemeVariant.Light);
        Pump();
        // A list makes only the items that its window shows, so the window is as large as the form.
        var size = root!.Bounds.Size;
        if (window.ClientSize != size)
        {
            (window.Width, window.Height) = (size.Width, size.Height);
            Pump();
        }

        foreach (var (container, under, over) in lines)
            ShowLines(container, under, over);
        var component = view.Form.Root;
        // the scroller is the client area; the view in it moves as it scrolls.
        var scroller = root.Children[1];
        var client = new Rect(scroller.TranslatePoint(default, root) ?? default, new Size(component.Get(P.Width), component.Get(P.Height)));
        var corner = view.TranslatePoint(default, root) ?? default;
        placeOf.Clear();
        layers.Clear();
        canvases.Clear();
        // The form can be another copy than the slots were found in.
        slots = null;
        NumberPanels();
        var places = new List<DesignPlace>
        {
            new(null, null, component.Class.ClassName, client, true, null, null, null, corner + InsideOf(component), [], null)
            {
                Cells = CellsOf(component, corner),
            },
        };
        placeOf[component] = places[0];
        AddPlaces(places, view, component, null, null, client, true);
        Places = places;
    }

    // A side as the document has it, where the layout has only rounded it to a whole pixel (a size, always up): a control that is put where it is
    // keeps its numbers.
    private static double Written(double drawn, double written) => Math.Abs(drawn - written) < 1 ? written : drawn;

    // Where the controls in a container show: its canvas, but for a Frame's, which covers the whole Frame and scrolls.
    private Rect ClientOf(Control control, Canvas host)
    {
        var area = control is RDFormsFrame frame ? InPicture(frame, frame.Client) : InPicture(host, new Rect(host.Bounds.Size));
        for (Visual? around = host; around is not null && !ReferenceEquals(around, root); around = around.GetVisualParent())
            if (around.ClipToBounds)
                area = area.Intersect(InPicture(around, new Rect(around.Bounds.Size)));
        return area;
    }

    private Rect InPicture(Visual visual, Rect area) => area.Translate(visual.TranslatePoint(default, root!) ?? default);

    // The number of each panel without a name, which the text says: the document's order, with what is written beside an own area.
    private void NumberPanels()
    {
        panels.Clear();
        if (view!.Form.Root.ArrangedDescendants().Any(component => component.IsUnnamed || component.OwnArea is not null))
        {
            var number = 0;
            foreach (var panel in Source.Components.Where(component => component.IsUnnamed))
                panels[Slots[panel]] = DesignControl.OfPanel(number++);
        }
    }

    // Where the children of a container count from, on the canvas they are drawn on.
    private static Point InsideOf(ComponentInstance container) => FormLayout.CornerOf(container) is var (x, y) ? new(x, y) : default;

    private static Rect Seen(Rect area, bool isEmpty) => ToRect(DesignSlots.Seen(AreaOf(area), isEmpty));

    private static IReadOnlyList<Rect> CellsOf(ComponentInstance container, Point corner)
    {
        var (used, inside) = (UsedCellsOf(container), FormLayout.CellAreaOf(container));
        return [.. FormLayout.CellsOf(container).Select((cell, at) => ToRect(DesignSlots.Seen(cell, !used.Contains(at), inside)).Translate(corner))];
    }

    // The cells of a container that hold a control, by their place among its CellsOf.
    private static HashSet<int> UsedCellsOf(ComponentInstance container) =>
        [.. container.Arranged.Select(FormLayout.CellOf).OfType<(int Row, int Column, int Columns)>().Select(cell => cell.Row * cell.Columns + cell.Column)];

    private static Rect ToRect(LayoutArea area) => new(area.X, area.Y, area.Width, area.Height);

    // What the layout says of a control, a panel without a name included.
    private static DesignPlace WithLayout(DesignPlace place, ComponentInstance component)
    {
        var edge = component.LayoutOfForm is null ? DockSide.None : FormLayout.EdgeOf(component);
        return place with
        {
            IsPanel = ComponentClasses.IsPanel(component.Class),
            IsOwnArea = component.IsOwnArea,
            PlacesControls = ComponentClasses.IsStackOrWrap(component.Class),
            Cell = FormLayout.CellOf(component) is var (row, column, columns) ? row * columns + column : null,
            IsPlaced = FormLayout.IsInLine(component) || edge != DockSide.None,
            Dock = edge,
        };
    }

    // Adds a panel without a name, on the canvas of its container: client is the part of what holds it that shows.
    private void AddPanel(List<DesignPlace> places, ComponentInstance panel, Point corner, DesignControl? parent, int? page, Rect client, bool isShown)
    {
        // A page's own area fills the page, and has its cells.
        var holder = panel.IsOwnArea ? panel.Container! : panel;
        var bounds = panel.IsOwnArea ? client : Seen(LaidOut(panel, corner), panel.Arranged.Count == 0);
        placeOf[panel] = WithLayout(new("", null, panel.Class.ClassName, bounds, isShown, null, parent, page, corner + InsideOf(holder), [], null)
        {
            Control = panels[panel],
            Client = bounds.Intersect(client),
            Label = FormDesign.LabelOf(panel),
            Cells = CellsOf(holder, corner),
        }, panel);
        places.Add(placeOf[panel]);
        layers.Add((null, panel));
    }

    // Where the tab of each page is in the part of the picture that its control shows in. A tab at a side is turned.
    private Rect[] TabsOf(RDFormsMultiPage control, int pages, Rect within)
    {
        var tabs = new Rect[pages];
        foreach (var (tab, header) in control.Headers)
        {
            if (tab < pages && header.TranslatePoint(default, root!) is { } one
                && header.TranslatePoint(new(header.Bounds.Width, header.Bounds.Height), root!) is { } other)
                tabs[tab] = new Rect(new Point(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y)), new Point(Math.Max(one.X, other.X), Math.Max(one.Y, other.Y)))
                    .Intersect(within);
        }
        return tabs;
    }

    // Where the layout puts a control, or a panel, whose container's canvas has its corner there.
    private static Rect LaidOut(ComponentInstance component, Point corner)
    {
        var (x, y) = FormLayout.OriginOf(component);
        return new(corner.X + x + component.Get(P.Left), corner.Y + y + component.Get(P.Top), component.Get(P.Width), component.Get(P.Height));
    }

    // The places of what a container holds, whose canvas is host: client is the part of the picture they show in.
    private void AddPlaces(List<DesignPlace> places, Canvas host, ComponentInstance holder, DesignControl? parent, int? page, Rect client, bool isShown)
    {
        // the order they are drawn in: by ZIndex, and for one ZIndex as the canvas holds them.
        var corner = host.TranslatePoint(default, root!) ?? default;
        canvases[holder] = (corner, client);
        if (holder.OwnArea is { } area && panels.TryGetValue(area, out var own))
        {
            AddPanel(places, area, corner, parent, page, client, isShown);
            (parent, page) = (own, null);
        }
        // The panels without a name on this canvas, each before the first control that the document has after it.
        var order = new Dictionary<ComponentInstance, int>(ReferenceEqualityComparer.Instance);
        var waiting = new Queue<ComponentInstance>();
        if (panels.Count > 0)
            Order(holder);

        foreach (var control in host.Children.OrderBy(child => child.ZIndex))
        {
            if (waiting.Count > 0 && components.TryGetValue(control, out var next) && order.TryGetValue(next, out var at))
                AddPanels(at);
            var origin = control.TranslatePoint(default, root!) ?? default;
            // a Line is where its ends are, which is what a move of it writes: the control is larger, by its pen.
            var bounds = control is RDFormsLine line
                ? line.Ends.Translate(corner)
                : new Rect(origin, control.Bounds.Size);
            if (unmodelled.TryGetValue(control, out var other))
            {
                places.Add(new DesignPlace(other.Name, null, other.TypeName, bounds, isShown, null, parent, page, origin, [], null));
                layers.Add((control, null));
                continue;
            }
            if (!components.TryGetValue(control, out var component))
                continue;
            var (directly, onPage, shown) = HolderOf(component);
            var from = FormLayout.OriginOf(component);
            if (component.Class.Has(P.Left) && component.Class.Has(P.Width))
                bounds = new Rect(corner.X + Written(bounds.X - corner.X, component.Get(P.Left) + from.X),
                    corner.Y + Written(bounds.Y - corner.Y, component.Get(P.Top) + from.Y),
                    Written(bounds.Width, component.Get(P.Width)), Written(bounds.Height, component.Get(P.Height)));

            var container = control as IRDFormsContainer;
            var canvas = container?.ChildHost.TranslatePoint(default, root!) ?? origin;
            var isEmptyPanel = ComponentClasses.IsPanel(component.Class) && component.Arranged.Count == 0;
            bounds = Seen(bounds, isEmptyPanel);
            IReadOnlyList<string> pages = [];
            int? selected = null;
            if (ReferenceEquals(component.Class, ComponentClasses.MultiPage))
            {
                pages = [.. component.Contents.Select(p => p.Get(P.Caption))];
                var index = component.Get(P.SelectedIndex);
                selected = index >= 0 && index < pages.Count ? index : null;
            }
            var self = new DesignControl(component.Name, component.Index);
            Rect? held = container is null ? null : isEmptyPanel ? bounds.Intersect(shown) : ClientOf(control, container.ChildHost);
            // A panel without a name has no control, whose edge ClientOf would meet.
            if (component.Holder is { IsUnnamed: true })
                held = held?.Intersect(shown);
            placeOf[component] = WithLayout(new DesignPlace(component.Name, component.Index, component.Class.ClassName, bounds, isShown,
                failures.GetValueOrDefault(component), directly, onPage, container is null ? canvas : canvas + InsideOf(component), pages, selected)
            {
                Control = self,
                Client = held,
                Cells = container is null ? [] : CellsOf(component, canvas),
                Tabs = control is RDFormsMultiPage tabbed ? TabsOf(tabbed, pages.Count, isShown ? bounds.Intersect(shown) : default) : [],
            }, component);
            places.Add(placeOf[component]);
            layers.Add((control, component));
            if (container is null)
                continue;
            if (ReferenceEquals(component.Class, ComponentClasses.MultiPage))
            {
                for (var number = 0; number < component.Contents.Count; number++)
                    if (view!.ControlOf(component.Contents[number]) is IRDFormsContainer sheet)
                        AddPlaces(places, sheet.ChildHost, component.Contents[number], self, number, held!.Value, isShown && number == selected);
            }
            else
                AddPlaces(places, container.ChildHost, component, self, null, held!.Value, isShown);
        }
        AddPanels(int.MaxValue);

        void Order(ComponentInstance directly)
        {
            foreach (var component in directly.Arranged)
            {
                order[component] = order.Count;
                if (!component.IsUnnamed)
                    continue;
                waiting.Enqueue(component);
                Order(component);
            }
        }

        void AddPanels(int before)
        {
            while (waiting.TryPeek(out var panel) && order[panel] < before)
            {
                var (directly, onPage, shown) = HolderOf(waiting.Dequeue());
                AddPanel(places, panel, corner, directly, onPage, shown, isShown);
            }
        }

        // What directly holds a component on this canvas, and the part of it that shows.
        (DesignControl?, int?, Rect) HolderOf(ComponentInstance component) =>
            component.Holder is { IsUnnamed: true } panel ? (panels[panel], null, placeOf[panel].Client!.Value) : (parent, page, client);
    }
}
