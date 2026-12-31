using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;

namespace RDCore.Forms.Tests.Rendering;

// Follows references from an object: its fields, the entries of what it holds, and what the libraries' tables keep for it as a key.
internal static class References
{
    private static readonly Assembly[] Libraries = [typeof(FormDefinition).Assembly, typeof(RDFormsFormWindow).Assembly];

    // The way from an object to the first control it holds, however far, or null where it holds none.
    public static string? PathToAControl(object from) => PathTo(from, held => held is Visual);

    // The way from an object to the first it holds that is looked for, or null where it holds none.
    public static string? PathTo(object from, Func<object, bool> isLookedFor)
    {
        var tables = TablesOf();
        var cameFrom = new Dictionary<object, (object? Holder, string By)>(ReferenceEqualityComparer.Instance) { [from] = (null, "") };
        var next = new Queue<object>([from]);
        while (next.TryDequeue(out var holder))
        {
            if (isLookedFor(holder))
                return Path(holder, cameFrom);
            foreach (var (held, by) in HeldBy(holder).Concat(tables.GetValueOrDefault(holder, [])))
            {
                if (IsFollowed(held) && cameFrom.TryAdd(held, (holder, by)))
                    next.Enqueue(held);
            }
        }
        return null;
    }

    private static string Path(object found, Dictionary<object, (object? Holder, string By)> cameFrom)
    {
        var path = found.GetType().Name;
        for (var at = cameFrom[found]; at.Holder is not null; at = cameFrom[at.Holder])
            path = $"{at.Holder.GetType().Name}.{at.By} > {path}";
        return path;
    }

    private static bool IsFollowed(object value) =>
        value is not (string or Pointer or MemberInfo or Module or Assembly) && !value.GetType().IsPrimitive && !value.GetType().IsEnum;

    private static IEnumerable<(object Held, string By)> HeldBy(object holder)
    {
        if (holder is Array array)
        {
            if (array.GetType().GetElementType()!.IsPrimitive)
                yield break;
            foreach (var item in array)
                if (item is not null)
                    yield return (item, "[]");
            yield break;
        }
        for (var type = holder.GetType(); type is not null; type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (!field.FieldType.IsPointer && !field.FieldType.IsByRefLike && field.GetValue(holder) is { } held)
                    yield return (held, field.Name);
            }
        }
    }

    // What each key of the libraries' ConditionalWeakTables holds: a table keeps its value as long as its key lives.
    private static Dictionary<object, List<(object Held, string By)>> TablesOf()
    {
        var held = new Dictionary<object, List<(object, string)>>(ReferenceEqualityComparer.Instance);
        foreach (var type in Libraries.SelectMany(library => library.GetTypes()).Where(type => !type.ContainsGenericParameters))
        {
            foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                if (!field.FieldType.IsGenericType || field.FieldType.GetGenericTypeDefinition() != typeof(ConditionalWeakTable<,>)
                    || field.GetValue(null) is not IEnumerable entries)
                    continue;
                foreach (var entry in entries)
                {
                    var key = entry.GetType().GetProperty("Key")!.GetValue(entry)!;
                    if (entry.GetType().GetProperty("Value")!.GetValue(entry) is not { } value)
                        continue;
                    if (!held.TryGetValue(key, out var values))
                        held.Add(key, values = []);
                    values.Add((value, $"{type.Name}.{field.Name}"));
                }
            }
        }
        return held;
    }
}
