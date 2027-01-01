using System.Collections;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Design;

// Following the text: a document whose form has the same controls in the same structure changes the form shown, and any other makes it again.
//  - A document is compared with the last document, not with the form shown: the controls write to their component.
//  - A control that holds none is made again, from its component given the document's values, so it is the one a new form would have.
//  - The form and its containers are given the values that changed.
//  - Where a change reaches further than what it was made to, or a control wrote over a value the document gives, the order in which the
//    form is loaded can show, and the form is made again.
public sealed partial class DesignForm
{
    // The last document's form, as it was read.
    private FormDefinition? last;
    // While the form shown follows the text: the component being changed, its property where it is only given that, the controls made
    // again, and whether a change reached another component or property.
    private bool following;
    private ComponentInstance? current;
    private PropertyDefinition? setting;
    private readonly HashSet<ComponentInstance> remade = new(ReferenceEqualityComparer.Instance);
    private bool disturbed;

    // How many times a form was made.
    internal int Rebuilds { get; private set; }

    private bool TryFollow(FormDefinition form)
    {
        if (last is null || view is null)
            return false;
        try
        {
            following = true;
            return Follow(last, view, form);
        }
        catch (Exception)
        {
            // made again, the form shows what fails, or fails the same way.
            return false;
        }
        finally
        {
            following = false;
            current = null;
            setting = null;
            remade.Clear();
            disturbed = false;
        }
    }

    private bool Follow(FormDefinition before, RDFormsFormView shown, FormDefinition form)
    {
        // the same text means another form in another format.
        if (before.Format != form.Format)
            return false;
        var (was, now, live) = (before.Components.ToList(), form.Components.ToList(), shown.Form.Components.ToList());
        if (was.Count != now.Count || was.Count != live.Count || !HasSamePanels(before, form))
            return false;
        var changes = new List<(ComponentInstance Live, ComponentInstance Next, List<PropertyDefinition> Changed)>();
        for (var i = 0; i < was.Count; i++)
        {
            // each container has as many as it had, in the order they are in: the structure is the same.
            if (!ReferenceEquals(was[i].Class, now[i].Class) || was[i].Name != now[i].Name || was[i].Index != now[i].Index
                || was[i].Contents.Count != now[i].Contents.Count || !was[i].UnmodelledContents.SequenceEqual(now[i].UnmodelledContents))
                return false;
            var changed = was[i].SetValues.Keys.Union(now[i].SetValues.Keys).Where(property => !SameValue(was[i], now[i], property)).ToList();
            if (changed.Count > 0)
                changes.Add((live[i], now[i], changed));
        }
        if (changes.Count == 0)
            return true;

        var changing = changes.Select(change => change.Live).ToHashSet<ComponentInstance>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < live.Count; i++)
            if (!changing.Contains(live[i]) && IsWrittenOver(live[i], was[i]))
                return false;
        if (!changes.All(change => CanFollow(shown, change.Live, change.Next, change.Changed, before)))
            return false;

        foreach (var (component, next, changed) in changes)
        {
            current = component;
            if (HoldsControls(component))
                foreach (var property in changed)
                {
                    setting = property;
                    Reload(component, () => Take(component, next, property));
                }
            else
            {
                setting = null;
                if (shown.Remake(component, () => Reload(component, () => TakeAll(component, next))) is not var (old, made))
                    return false;
                components.Remove(old);
                components[made] = component;
                remade.Add(component);
            }
        }
        current = null;
        Layout();
        if (disturbed)
            return false;
        last = form.Copy();
        return true;
    }

    // Whether two forms have the same panels without a name, at the same places in their layouts.
    private static bool HasSamePanels(FormDefinition one, FormDefinition other)
    {
        var (panels, others) = (Panels(one), Panels(other));
        return panels.Count == others.Count && panels.Zip(others).All(pair => pair.First.At == pair.Second.At
            && ReferenceEquals(pair.First.Panel.Class, pair.Second.Panel.Class) && pair.First.Panel.Arranged.Count == pair.Second.Panel.Arranged.Count
            && pair.First.Panel.UnmodelledContents.SequenceEqual(pair.Second.Panel.UnmodelledContents)
            && pair.First.Panel.SetValues.Keys.Union(pair.Second.Panel.SetValues.Keys)
                .All(property => SameValue(pair.First.Panel, pair.Second.Panel, property)));

        static List<(int At, ComponentInstance Panel)> Panels(FormDefinition form) =>
            [.. form.Root.ArrangedDescendants().Prepend(form.Root)
                .SelectMany((component, at) => new[] { component.IsUnnamed ? component : null, component.OwnArea }
                    .OfType<ComponentInstance>().Select(panel => (at, panel)))];
    }

    private bool CanFollow(RDFormsFormView shown, ComponentInstance component, ComponentInstance next, List<PropertyDefinition> changed,
        FormDefinition before)
    {
        if (component.Class.Kind == ComponentKind.Menu || failures.ContainsKey(component)
            || chosen.ContainsKey(new DesignControl(component.Name, component.Index)))
            return false;
        // a docked box is placed with the others.
        if (component.Class.Has(P.Align) && (component.Get(P.Align) != Align.None || next.Get(P.Align) != Align.None))
            return false;
        // so is one in a panel, or in the rows and columns of its container.
        if (component.Holder is { } holder && (holder.OwnArea is not null || ComponentClasses.IsPanel(holder.Class))
            || ComponentClasses.IsPanel(component.Class))
            return false;
        // so is one that is held to other sides of its container than the left and the top.
        if (before.Format == FormFormat.V2026_1 && component.Class.Kind != ComponentKind.Root && !(IsPlacedByItself(component) && IsPlacedByItself(next)))
            return false;
        if (!HoldsControls(component))
            return true;
        // a MultiPage is laid out around its tabs, which nearly all of its properties and its pages' change: only its place is given.
        if ((component.Class == ComponentClasses.MultiPage || component.Class == ComponentClasses.Page)
            && !changed.All(property => property == P.Left || property == P.Top))
            return false;
        // the values to replace are the document's, and so is the size: a box that sized itself to its picture isn't loaded as it is now.
        var was = component.Class.Kind == ComponentKind.Root ? before.Root : before.Find(component.Name, component.Index);
        return (component.Class.Kind == ComponentKind.Root || shown.ControlOf(component) is IRDFormsContainer)
            && was is not null && changed.Concat(component.SetValues.Keys.Where(IsBounds))
                .All(property => Same(component.GetBoxed(property), was.GetBoxed(property)));
    }

    private static bool HoldsControls(ComponentInstance component) => component.Class.Kind == ComponentKind.Root || component.Class.IsContainer;

    // Whether a control wrote over one of the document's values, its place and size apart, in pixels and in its scale: a box aligned in
    // another container than the form, which is not aligned there.
    private bool IsWrittenOver(ComponentInstance live, ComponentInstance was) =>
        live.SetValues.Keys.Any(property => !property.RunTimeOnly && !IsBounds(property) && !IsScaledSize(property)
            && property != P.Margin && !(property == P.SelectedIndex && chosen.ContainsKey(new DesignControl(live.Name, live.Index)))
            && !Same(live.GetBoxed(property), was.GetBoxed(property)));

    private static bool IsBounds(PropertyDefinition property) =>
        property == P.Left || property == P.Top || property == P.Width || property == P.Height;

    // The size in the scale of the form or box, which follows from its size where its scale is not one of its own.
    private static bool IsScaledSize(PropertyDefinition property) => property == P.ScaleWidth || property == P.ScaleHeight;

    private void OnPropertyChanged(object? sender, ComponentPropertyChangedEventArgs e)
    {
        // what a control has from its container follows the container's, on a new form as on this one.
        if (!following || e.Property.RunTimeOnly || e.IsInherited || Same(e.Before, e.After))
            return;
        var isOwn = ReferenceEquals(sender, current) && (setting is null || setting == e.Property || IsScaledSize(e.Property));
        // a control made again can find its size as it is laid out.
        var isFitted = current is null && IsBounds(e.Property) && remade.Contains((ComponentInstance)sender!);
        disturbed |= !isOwn && !isFitted;
    }

    // Changes a component as a new form would have it: its place follows from its document's values.
    private void Reload(ComponentInstance component, Action change)
    {
        if (FormLayout.Of(view!.Form) is { } layout)
            layout.Reload(component, change);
        else
            change();
    }

    // Whether a control is held to its left and its top side by its Left and its Top, so that nothing but its document's values places it.
    private static bool IsPlacedByItself(ComponentInstance component) =>
        FormLayout.EdgeOf(component) == DockSide.None && !component.IsSet(P.Anchor) && !component.IsSet(P.Margin)
        && (!component.Class.Has(P.Anchor) || component.IsSet(P.Left) && component.IsSet(P.Top));

    private static void Take(ComponentInstance component, ComponentInstance next, PropertyDefinition property)
    {
        if (next.SetValues.TryGetValue(property, out var value))
            component.TryRead(property, ItemCollection.ForCopy(value));
        else
            component.Reset(property);
    }

    // Gives a component the values of another, in their order, as FormDefinition.Copy does.
    private static void TakeAll(ComponentInstance component, ComponentInstance next)
    {
        var kept = component.SetValues.ToDictionary();
        foreach (var property in kept.Keys)
            component.Reset(property);
        foreach (var (property, value) in next.SetValues)
            // a picture that is the same keeps its bytes, by which its decoded picture is found.
            component.TryRead(property, value is byte[] && kept.GetValueOrDefault(property) is var old && Same(old, value) ? old : ItemCollection.ForCopy(value));
    }

    private static bool SameValue(ComponentInstance one, ComponentInstance other, PropertyDefinition property) =>
        one.SetValues.TryGetValue(property, out var value) && other.SetValues.TryGetValue(property, out var otherValue) && Same(value, otherValue);

    // Whether two values are the same, a picture's by its bytes and a list's by its items.
    private static bool Same(object? one, object? other) => (one, other) switch
    {
        _ when Equals(one, other) => true,
        (byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b),
        (ListItem a, ListItem b) => Same(a.Icon, b.Icon) && a with { Icon = b.Icon } == b,
        (StatusBarItem a, StatusBarItem b) => Same(a.Icon, b.Icon) && a with { Icon = b.Icon } == b,
        (ListImage a, ListImage b) => Same(a.Picture, b.Picture) && a with { Picture = b.Picture } == b,
        (string, _) or (_, string) => false,
        (IEnumerable a, IEnumerable b) => a.Cast<object?>().SequenceEqual(b.Cast<object?>(), Values.Instance),
        _ => false,
    };

    private sealed class Values : IEqualityComparer<object?>
    {
        public static readonly Values Instance = new();

        bool IEqualityComparer<object?>.Equals(object? x, object? y) => Same(x, y);

        int IEqualityComparer<object?>.GetHashCode(object? obj) => 0;
    }
}
