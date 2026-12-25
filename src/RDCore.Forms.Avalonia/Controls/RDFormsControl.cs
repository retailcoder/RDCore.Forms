// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// The component an Avalonia control shows, and the sink its events go to.
/// </summary>
/// <remarks>
/// Every control of this namespace is given its component when it is created. The sink is inherited: set on a form's window, it
/// reaches every control on the form. A control with no sink raises nothing, which is how a form shows in a designer's preview.
/// </remarks>
public static class RDFormsControl
{
    /// <summary>
    /// The component a control shows.
    /// </summary>
    public static readonly AttachedProperty<ComponentInstance?> InstanceProperty =
        AvaloniaProperty.RegisterAttached<Control, ComponentInstance?>("Instance", typeof(RDFormsControl));

    /// <summary>
    /// The sink a control's events go to, inherited from the control's ancestors.
    /// </summary>
    public static readonly AttachedProperty<IComponentEventSink?> EventSinkProperty =
        AvaloniaProperty.RegisterAttached<Control, IComponentEventSink?>("EventSink", typeof(RDFormsControl), inherits: true);

    /// <summary>
    /// The clock a Timer counts its interval on, and the time between the draws ProgressBars ask for, inherited from the control's
    /// ancestors.
    /// </summary>
    public static readonly AttachedProperty<TimeProvider?> TimeProviderProperty =
        AvaloniaProperty.RegisterAttached<Control, TimeProvider?>("TimeProvider", typeof(RDFormsControl), inherits: true);

    /// <summary>
    /// Gets the component a control shows.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The component, or <see langword="null"/> where the control shows none.</returns>
    public static ComponentInstance? GetInstance(Control control) => control.GetValue(InstanceProperty);

    /// <summary>
    /// Sets the component a control shows.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <param name="instance">The component.</param>
    public static void SetInstance(Control control, ComponentInstance? instance) => control.SetValue(InstanceProperty, instance);

    /// <summary>
    /// Gets the sink a control's events go to.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The sink, or <see langword="null"/> where the control and its ancestors have none.</returns>
    public static IComponentEventSink? GetEventSink(Control control) => control.GetValue(EventSinkProperty);

    /// <summary>
    /// Sets the sink the events of a control and of the controls it holds go to.
    /// </summary>
    /// <param name="control">The control, usually a form's window.</param>
    /// <param name="sink">The sink.</param>
    public static void SetEventSink(Control control, IComponentEventSink? sink) => control.SetValue(EventSinkProperty, sink);

    /// <summary>
    /// Gets the clock a Timer on a control counts its interval on.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The clock set on the control or its ancestors, or <see cref="TimeProvider.System"/> where none is set.</returns>
    public static TimeProvider GetTimeProvider(Control control) => control.GetValue(TimeProviderProperty) ?? TimeProvider.System;

    /// <summary>
    /// Sets the clock the Timers on a control and on the controls it holds count their intervals on.
    /// </summary>
    /// <param name="control">The control, usually a form's window.</param>
    /// <param name="clock">The clock, or <see langword="null"/> for <see cref="TimeProvider.System"/>.</param>
    public static void SetTimeProvider(Control control, TimeProvider? clock) => control.SetValue(TimeProviderProperty, clock);

    // The arguments as the handlers left them, or null where the control has no component or no sink, and nothing is raised.
    internal static FormValue[]? Raise(Control control, EventDefinition definition, params FormValue[] arguments)
    {
        if (GetInstance(control) is not { } instance || GetEventSink(control) is not { } sink)
            return null;
        Send(sink, instance, definition, arguments, byRemoval: false);
        return arguments;
    }

    // An event of a component to a sink it had: its control can have left the form since.
    internal static void RaiseTo(IComponentEventSink sink, ComponentInstance instance, EventDefinition definition, params FormValue[] arguments) =>
        Send(sink, instance, definition, arguments, byRemoval: false);

    // The Click of a list's RemoveItem, which VB6 does not raise (ComponentInstance.ClickByRemoval).
    internal static void RaiseRemovalClick(Control control)
    {
        if (GetInstance(control) is { } instance && GetEventSink(control) is { } sink)
            Send(sink, instance, Events.Click, [], byRemoval: true);
    }

    // Each raise says its own, so that one a handler causes inside a removal's Click is not taken for it.
    private static void Send(IComponentEventSink sink, ComponentInstance instance, EventDefinition definition, FormValue[] arguments, bool byRemoval)
    {
        var outer = instance.ClickByRemoval;
        instance.ClickByRemoval = byRemoval;
        try
        {
            Call(sink, instance, definition, arguments);
        }
        finally
        {
            instance.ClickByRemoval = outer;
        }
    }

    // The handlers of each sink, which is a form's, that run now, and what waits for the outermost to return. UI thread only.
    private static readonly ConditionalWeakTable<IComponentEventSink, Handlers> handlers = new();

    private sealed class Handlers
    {
        public int Running { get; set; }

        public Action? Then { get; set; }
    }

    // Every event goes to its sink here.
    private static void Call(IComponentEventSink sink, ComponentInstance instance, EventDefinition definition, FormValue[] arguments)
    {
        var called = handlers.GetValue(sink, _ => new Handlers());
        called.Running++;
        try
        {
            sink.Raise(instance, definition, arguments);
        }
        finally
        {
            called.Running--;
            if (called is { Running: 0, Then: { } then })
            {
                called.Then = null;
                then();
            }
        }
    }

    // Whether a handler of the sink's form runs.
    internal static bool IsInHandler(IComponentEventSink sink) => handlers.TryGetValue(sink, out var called) && called.Running > 0;

    // Runs an action once no handler of the sink's form runs: at once, where none does.
    internal static void AfterHandlers(IComponentEventSink sink, Action action)
    {
        if (IsInHandler(sink))
            handlers.GetValue(sink, _ => new Handlers()).Then += action;
        else
            action();
    }

    // An event of a component a part of its control raises, such as its drawing surface, to the sink the part has.
    internal static void RaiseFor(Control part, ComponentInstance instance, EventDefinition definition)
    {
        if (GetEventSink(part) is { } sink)
            Call(sink, instance, definition, []);
    }

    // Whether control is the innermost component under the pointer. A routed pointer event bubbles, so a press on a button inside a
    // Frame reaches the Frame too, where it is not the Frame's: VB raises the innermost control's event and nothing above it. The
    // walk stops at the first visual that shows a component. A template part shows none, so a press on a Label's text is the Label's.
    // An open list's popup is its combo's, so that the focus going into the list and back raises no LostFocus and GotFocus.
    internal static bool Owns(Control control, object? source) => ReferenceEquals(ControlKeys.Owner(source), control);
}
