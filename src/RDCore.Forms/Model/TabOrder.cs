using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Model;

// The order Tab goes through a form's controls in: one order across the form, which a running form and a designer both ask here.
internal static class TabOrder
{
    // The components with a TabIndex, by it, a tie in the order given. One past the last place takes the first place that no other has.
    public static IReadOnlyList<ComponentInstance> Of(IEnumerable<ComponentInstance> shown)
    {
        var indexed = shown.Where(c => c.Class.Has(P.TabIndex)).ToList();
        var places = new Dictionary<ComponentInstance, int>(ReferenceEqualityComparer.Instance);
        foreach (var component in indexed)
            places[component] = component.Get(P.TabIndex);
        var taken = places.Values.Where(place => place < indexed.Count).ToHashSet();
        foreach (var component in indexed.Where(c => places[c] >= indexed.Count))
        {
            var free = Enumerable.Range(0, indexed.Count).First(place => !taken.Contains(place));
            places[component] = free;
            taken.Add(free);
        }
        // OrderBy is stable, so a tie keeps the order given.
        return [.. indexed.OrderBy(c => places[c])];
    }
}
