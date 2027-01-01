using System.Globalization;
using System.IO.Abstractions;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
    // An empty cell, and a panel, that is smaller than this is drawn as large as this, over the controls.
    private const double SmallestPanel = 16;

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
    // The lines drawn for the panels: under the controls of a container, and over them.
    private readonly List<(ComponentInstance Container, PanelLines Under, PanelLines Over)> lines = [];
    private DockPanel? root;
    private RDFormsFormView? view;
    // The picture of the form as it is now, once it was drawn.
    private DesignPicture? drawn;
    private bool disposed;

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
    /// container before what it holds. Empty before a first form.
    /// </summary>
    public IReadOnlyList<DesignPlace> Places { get; private set; } = [];

    /// <summary>
    /// Shows a document. Where it holds no form, the last one stays.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <returns>What the reader made of the text: its form, which this object never changes, and its diagnostics.</returns>
    public FormXamlRead Read(string document)
    {
        Check();
        var read = FormXaml.Read(document);
        if (read.Form is not { } form)
            return read;

        if (!TryFollow(form))
        {
            // the controls write to their component, so they are given a copy.
            last = null;
            Show(form.Copy());
            last = form.Copy();
        }
        return read;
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
        var size = new PixelSize(Math.Max(1, (int)Math.Ceiling(root.Bounds.Width * scale)), Math.Max(1, (int)Math.Ceiling(root.Bounds.Height * scale)));
        using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        bitmap.Render(root);
        var stride = size.Width * 4;
        var pixels = new byte[stride * size.Height];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(size), pinned.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            pinned.Free();
        }
        if (bitmap.Format == PixelFormats.Rgba8888)
            for (var at = 0; at < pixels.Length; at += 4)
                (pixels[at], pixels[at + 2]) = (pixels[at + 2], pixels[at]);
        return drawn = new DesignPicture(size.Width, size.Height, scale, pixels);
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
        // The picture shows hidden controls, which take their room in it.
        _ = FormLayout.Of(form, showsHidden: true);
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
            below.Add(new(new Rect(0, 0, container.Get(P.Width), container.Get(P.Height)), null));
        AddInside(container, null);
        AddPanels(container);
        under.Boxes = below;
        over.Boxes = above;

        void AddPanels(ComponentInstance holder)
        {
            foreach (var panel in holder.Arranged.Where(held => ComponentClasses.IsPanel(held.Class)))
            {
                var area = ToRect(FormLayout.AreaDrawn(panel));
                Rect? shown = FormLayout.ShownOf(panel) is { } around ? ToRect(around) : null;
                if (area.Width < SmallestPanel || area.Height < SmallestPanel)
                    above.Add(new(Enlarged(area, null), shown));
                else if (panel.IsUnnamed)
                    below.Add(new(area, shown));
                if (!panel.IsUnnamed)
                    continue;
                AddInside(panel, ToRect(FormLayout.ShownIn(panel)));
                AddPanels(panel);
            }
        }

        void AddInside(ComponentInstance holder, Rect? shown)
        {
            var arranger = ComponentClasses.IsPanel(holder.Class) ? holder : holder.OwnArea;
            var inside = ToRect(FormLayout.InsideOf(holder));
            if (arranger is not null && arranger.Get(P.Padding) != default)
                below.Add(new(inside, shown));
            var cells = FormLayout.CellsOf(holder);
            var taken = cells.Count == 0 ? [] : holder.Arranged.Select(FormLayout.CellOf).ToHashSet();
            for (var i = 0; i < cells.Count; i++)
            {
                var cell = ToRect(cells[i]);
                // The line between two cells is the last pixel of the first one, which a control held to the left and the top leaves free.
                if (cell.X > inside.X)
                    below.Add(new(new Rect(cell.X - 1, cell.Y, 1, cell.Height), shown));
                if (cell.Y > inside.Y)
                    below.Add(new(new Rect(cell.X, cell.Y - 1, cell.Width, 1), shown));
                if ((cell.Width < SmallestPanel || cell.Height < SmallestPanel) && !taken.Contains(i))
                    above.Add(new(Enlarged(cell, inside), shown));
            }
        }

        static Rect ToRect(LayoutArea area) => new(area.X, area.Y, area.Width, area.Height);

        // At the far side of what it is in, it grows the other way.
        static Rect Enlarged(Rect area, Rect? within)
        {
            var (width, height) = (Math.Max(area.Width, SmallestPanel), Math.Max(area.Height, SmallestPanel));
            return within is { } around
                ? new Rect(Math.Max(around.X, Math.Min(area.X, around.Right - width)), Math.Max(around.Y, Math.Min(area.Y, around.Bottom - height)), width, height)
                : new Rect(area.X, area.Y, width, height);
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
        Pump();
        foreach (var (container, under, over) in lines)
            ShowLines(container, under, over);
        var component = view!.Form.Root;
        // the scroller is the client area; the view in it moves as it scrolls.
        var scroller = root!.Children[1];
        var client = new Rect(scroller.TranslatePoint(default, root) ?? default, new Size(component.Get(P.Width), component.Get(P.Height)));
        var places = new List<DesignPlace>
        {
            new(null, null, component.Class.ClassName, client, true, null, null, null, view.TranslatePoint(default, root) ?? default, [], null),
        };
        AddPlaces(places, view, null, null, true);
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
        {
            if (around.ClipToBounds)
                area = area.Intersect(InPicture(around, new Rect(around.Bounds.Size)));
            // what the panels without a name show of it.
            if (around.Clip is { } clip)
                area = area.Intersect(InPicture(around, clip.Bounds));
        }
        return area;
    }

    private Rect InPicture(Visual visual, Rect area) => area.Translate(visual.TranslatePoint(default, root!) ?? default);

    private void AddPlaces(List<DesignPlace> places, Canvas host, DesignControl? parent, int? page, bool isShown)
    {
        // the order they are drawn in: by ZIndex, and for one ZIndex as the canvas holds them.
        var corner = host.TranslatePoint(default, root!) ?? default;
        foreach (var control in host.Children.OrderBy(child => child.ZIndex))
        {
            var origin = control.TranslatePoint(default, root!) ?? default;
            // a Line is where its ends are, which is what a move of it writes: the control is larger, by its pen.
            var bounds = control is RDFormsLine line
                ? line.Ends.Translate(corner)
                : new Rect(origin, control.Bounds.Size);
            if (unmodelled.TryGetValue(control, out var other))
            {
                places.Add(new DesignPlace(other.Name, null, other.TypeName, bounds, isShown, null, parent, page, origin, [], null));
                continue;
            }
            if (!components.TryGetValue(control, out var component))
                continue;
            var from = FormLayout.OriginOf(component);
            if (component.Class.Has(P.Left) && component.Class.Has(P.Width))
                bounds = new Rect(corner.X + Written(bounds.X - corner.X, component.Get(P.Left) + from.X),
                    corner.Y + Written(bounds.Y - corner.Y, component.Get(P.Top) + from.Y),
                    Written(bounds.Width, component.Get(P.Width)), Written(bounds.Height, component.Get(P.Height)));

            var container = control as IRDFormsContainer;
            var inside = container?.ChildHost.TranslatePoint(default, root!) ?? origin;
            IReadOnlyList<string> pages = [];
            int? selected = null;
            if (ReferenceEquals(component.Class, ComponentClasses.MultiPage))
            {
                pages = [.. component.Contents.Select(p => p.Get(P.Caption))];
                var index = component.Get(P.SelectedIndex);
                selected = index >= 0 && index < pages.Count ? index : null;
            }
            var self = new DesignControl(component.Name, component.Index);
            places.Add(new DesignPlace(component.Name, component.Index, component.Class.ClassName, bounds, isShown,
                failures.GetValueOrDefault(component), parent, page, inside, pages, selected)
            {
                Client = container is null ? null : ClientOf(control, container.ChildHost),
            });
            if (container is null)
                continue;
            if (ReferenceEquals(component.Class, ComponentClasses.MultiPage))
            {
                for (var number = 0; number < component.Contents.Count; number++)
                    if (view!.ControlOf(component.Contents[number]) is IRDFormsContainer held)
                        AddPlaces(places, held.ChildHost, self, number, isShown && number == selected);
            }
            else
                AddPlaces(places, container.ChildHost, self, null, isShown);
        }
    }
}
