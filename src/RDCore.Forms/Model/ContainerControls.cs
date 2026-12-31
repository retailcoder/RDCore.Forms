using System.Collections;

namespace RDCore.Forms.Model;

/// <summary>
/// The controls a container holds, at any depth, as a program reaches them: the <c>Controls</c> of a Frame or of a page. They are the form's
/// <see cref="FormDefinition.Controls"/> that are in the container, in the same order, and each is one of the form's controls too.
/// </summary>
/// <remarks>
/// <para>
/// The collection reads the form at each call: it holds no control itself, and follows the controls added, removed and moved.
/// </para>
/// <para>
/// On a UserForm that is not ported, the errors are Microsoft Forms 2.0's: -2147024809 where a name or an index finds no control, and 444 where a
/// control of the form's file would be removed.
/// </para>
/// </remarks>
public sealed class ContainerControls : IReadOnlyList<ComponentInstance>
{
    private readonly FormDefinition form;

    private ContainerControls(FormDefinition form, ComponentInstance container)
    {
        this.form = form;
        Container = container;
    }

    /// <summary>
    /// The controls of a container of a form.
    /// </summary>
    /// <param name="form">The form the container is on.</param>
    /// <param name="container">The container.</param>
    /// <returns>The controls it holds.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="container"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="container"/> is not a control of <paramref name="form"/> that holds controls.</exception>
    public static ContainerControls Of(FormDefinition form, ComponentInstance container)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(container);
        if (!container.Class.IsContainer || !form.Root.Descendants().Contains(container))
            throw new ArgumentException($"{container.Name} is not a container of {form.Name}.", nameof(container));
        return new ContainerControls(form, container);
    }

    /// <summary>
    /// The container whose controls these are.
    /// </summary>
    public ComponentInstance Container { get; }

    /// <summary>
    /// How many controls the container holds, those in the containers it holds included.
    /// </summary>
    public int Count => All.Count;

    /// <summary>
    /// The control at an index, from 0.
    /// </summary>
    /// <param name="index">The control's index.</param>
    /// <returns>The control.</returns>
    /// <exception cref="FormErrorException">No control has the index: 5, Invalid procedure call or argument.</exception>
    public ComponentInstance this[int index] =>
        Find(index) ?? throw new FormErrorException(Container.IsOnUserForm ? FormError.UserFormInvalidArgument : FormError.InvalidProcedureCall);

    /// <summary>
    /// The control of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The control's name.</param>
    /// <returns>The control.</returns>
    /// <exception cref="FormErrorException">
    /// No control in the container has the name, though one elsewhere on the form may: 730, Control not found.
    /// </exception>
    public ComponentInstance this[string name] =>
        Find(name) ?? throw new FormErrorException(Container.IsOnUserForm ? FormError.UserFormObjectNotFound : FormError.ControlNotFound(name));

    /// <summary>
    /// Adds a control to the container, as <see cref="FormDefinition.AddControl(string, string, ComponentInstance?)"/> does: hidden, and last
    /// of the controls already there.
    /// </summary>
    /// <param name="progId">The ProgID of the control's class, such as <c>RDForms.CommandButton</c>, without regard to case.</param>
    /// <param name="name">
    /// The control's name, which no other component of the form has; <see langword="null"/> gives it its class's name and the first free number,
    /// such as <c>Text1</c>.
    /// </param>
    /// <returns>The control added.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="progId"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">
    /// As <see cref="FormDefinition.AddControl(string, string, ComponentInstance?)"/>.
    /// </exception>
    public ComponentInstance Add(string progId, string? name = null) =>
        form.AddControl(progId, name ?? form.FreeName(ComponentClasses.ByTypeName(progId)?.DefaultName ?? ""), Container);

    /// <summary>
    /// Removes the control at an index, with the controls it holds.
    /// </summary>
    /// <param name="index">The control's index.</param>
    /// <exception cref="FormErrorException">
    /// No control has the index: 5, Invalid procedure call or argument. Otherwise as
    /// <see cref="FormDefinition.RemoveControl(ComponentInstance)"/>.
    /// </exception>
    public void Remove(int index) => form.RemoveControl(this[index]);

    /// <summary>
    /// Removes the control of a name, compared without regard to case, with the controls it holds.
    /// </summary>
    /// <param name="name">The control's name.</param>
    /// <exception cref="FormErrorException">
    /// No control in the container has the name: 730, Control not found. Otherwise as
    /// <see cref="FormDefinition.RemoveControl(ComponentInstance)"/>.
    /// </exception>
    public void Remove(string name) =>
        form.RemoveControl(Find(name) ?? throw new FormErrorException(Container.IsOnUserForm
            ? FormError.UserFormInvalidArgument : FormError.ControlNotFound(name)));

    /// <summary>
    /// Removes every control the container holds.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// One of them was not added at run time, or is an element of a control array: 729, and nothing is removed.
    /// </exception>
    public void Clear()
    {
        if (All.Any(control => !form.IsAddedAtRunTime(control) || control.Index is not null))
            throw new FormErrorException(Container.IsOnUserForm ? FormError.UserFormDesignTimeControls : FormError.CanOnlyRemoveAddedControls);
        foreach (var control in Container.Contents.Reverse().ToList())
            form.RemoveControl(control);
    }

    /// <inheritdoc/>
    public IEnumerator<ComponentInstance> GetEnumerator() => All.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private ComponentInstance? Find(int index) => All is var all && index >= 0 && index < all.Count ? all[index] : null;

    private ComponentInstance? Find(string name) =>
        All.FirstOrDefault(control => string.Equals(control.Name, name, StringComparison.OrdinalIgnoreCase));

    private IReadOnlyList<ComponentInstance> All
    {
        get
        {
            var held = Container.Descendants().ToHashSet(ReferenceEqualityComparer.Instance);
            return [.. form.Controls.Where(held.Contains)];
        }
    }
}
