using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A StatusBar: a control that shows a <see cref="ComponentClasses.StatusBar"/> component's items from left to right, a column for each, or
/// its <c>Caption</c> over them all while it has one.
/// </summary>
/// <remarks>
/// A click of the left button on an enabled item raises ItemClick, after MouseUp. A double click raises one ItemClick, then DblClick. It takes
/// no focus.
/// </remarks>
public sealed class RDFormsStatusBar : Grid
{
    private readonly ComponentInstance instance;
    private readonly ItemIcons icons = new();
    private StatusBarItem? pressed;
    private StatusBarItem? clicked;

    static RDFormsStatusBar()
    {
        ControlEvents.AttachMouse<RDFormsStatusBar>(DblClick.InPlaceOfMouseDown);
        // After AttachMouse, so that ItemClick follows MouseUp.
        PointerReleasedEvent.AddClassHandler<RDFormsStatusBar>((bar, _) => bar.RaiseItemClick(), handledEventsToo: true);
    }

    /// <summary>
    /// Creates a control that shows a StatusBar.
    /// </summary>
    /// <param name="instance">The StatusBar.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a StatusBar.</exception>
    public RDFormsStatusBar(ComponentInstance instance)
    {
        this.instance = instance;
        ClipToBounds = true;
        ComponentBinding.Bind(this, instance, ComponentClasses.StatusBar, Apply);
        ComponentBinding.FollowVariant(this, () =>
        {
            Background = ComponentBinding.Brush(this, SystemColor.ButtonFace);
            SetValue(TextElement.ForegroundProperty, ComponentBinding.Brush(this, SystemColor.ButtonText));
        });
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.StatusBar);

    // The item under a press or a release is read before the program's MouseDown or MouseUp runs, which can change the items.
    /// <inheritdoc/>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
            pressed = ItemAt(e);
    }

    /// <inheritdoc/>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left)
            return;
        clicked = ItemAt(e) is { Enabled: true } item && ReferenceEquals(item.Identity, pressed?.Identity) ? item : null;
        pressed = null;
    }

    private void RaiseItemClick()
    {
        var item = clicked;
        clicked = null;
        // The Caption is none of the items, and the handler of MouseUp may have removed the item.
        var items = StatusBarItems.Of(instance);
        if (item is not null && !ControlEvents.IsSecondPress(this) && items.IndexOf(item) is >= 0 and var index)
            RDFormsControl.Raise(this, Events.StatusBarItemClick, FormValue.FromObject(items[index]));
    }

    private StatusBarItem? ItemAt(PointerEventArgs e) => Children.OfType<Cell>().FirstOrDefault(cell => cell.Bounds.Contains(e.GetPosition(this)))?.Item;

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        if (e.Property.Name is not (nameof(P.Caption) or nameof(P.Items)))
        {
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
            return;
        }

        Children.Clear();
        ColumnDefinitions.Clear();
        var items = instance.Get(P.StatusBarItems);
        icons.Take([.. items.Select(item => item.Icon)]);
        if (instance.Get(P.Caption) is { Length: > 0 } caption)
            Show(new StatusBarItem { Caption = caption, Spring = true }, new TextBlock { Text = caption });
        else
            for (var index = 0; index < items.Count; index++)
                if (items[index] is { Visible: true } item)
                    Show(item, icons.At(index) is { } icon ? new ItemView(item.Caption, icon) : new TextBlock { Text = item.Caption });
    }

    // The next column, with a line at its right. The columns that are Spring share what the others leave.
    private void Show(StatusBarItem item, Control content)
    {
        content.VerticalAlignment = VerticalAlignment.Center;
        content.HorizontalAlignment = item.Alignment switch
        {
            Model.TextAlignment.RightJustify => HorizontalAlignment.Right,
            Model.TextAlignment.Center => HorizontalAlignment.Center,
            _ => HorizontalAlignment.Left,
        };
        var cell = new Cell(item)
        {
            Child = content,
            Padding = new Thickness(4, 0),
            BorderBrush = ComponentBinding.Brush(this, SystemColor.ButtonShadow),
            BorderThickness = new Thickness(0, 0, 1, 0),
            ClipToBounds = true,
            // Drawn disabled and left enabled, as a tab is: the press on it is still the StatusBar's.
            Opacity = item.Enabled ? 1 : 0.5,
        };
        ToolTip.SetTip(cell, item.ToolTipText.Length > 0 ? item.ToolTipText : null);
        AutomationProperties.SetName(cell, item.Caption.Length > 0 ? item.Caption : item.ToolTipText);
        SetColumn(cell, Children.Count);
        ColumnDefinitions.Add(new ColumnDefinition(item.Spring ? GridLength.Star : item.AutoSize ? GridLength.Auto : new GridLength(item.Width)));
        Children.Add(cell);
    }

    // An item as it is shown. A screen reader reads its name: its text, or its tooltip where it has none.
    private sealed class Cell(StatusBarItem item) : Border
    {
        public StatusBarItem Item { get; } = item;

        protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.Text);
    }
}
