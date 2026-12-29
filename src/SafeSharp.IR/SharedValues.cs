using System.Collections.Immutable;

namespace SafeSharp.IR;

/// <summary>
/// What a copy of a value means: nothing more, another share of every string and shared object in it (ADR-0027, ADR-0054), or nothing that is allowed, because
/// an object in it has one owner (ADR-0030). A mark on the struct itself could be wrong, and the verifier would then accept a copy
/// that counts nothing or an object with two owners, so this looks at the fields, at any depth. It also knows which classes are
/// resources.
/// </summary>
public sealed class SharedValues
{
    /// <summary>The structs with a string or a shared object, and those with an object or array. A struct with both is in both.</summary>
    private readonly HashSet<ClassId> _withText;
    private readonly HashSet<ClassId> _withOwner;
    private readonly HashSet<ClassId> _resources;

    /// <param name="classes">Can be invalid: a struct that contains itself or something unknown ends no loop.</param>
    public SharedValues(ImmutableArray<MirClass> classes)
    {
        _resources = [.. classes.Where(c => c.IsResource).Select(c => c.Id)];
        var containers = classes.Where(c => c.IsStruct)
            .SelectMany(c => c.Fields.Where(f => f.Type.Kind == MirTypeKind.Struct).Select(f => (Inner: f.Type.Class, Outer: c.Id)))
            .ToLookup(p => p.Inner, p => p.Outer);
        _withText = StructsWith(t => t.IsCounted);
        _withOwner = StructsWith(t => t.IsOwner);

        HashSet<ClassId> StructsWith(Func<MirType, bool> isPart)
        {
            var found = new HashSet<ClassId>();
            var pending = new Stack<ClassId>(classes.Where(c => c.IsStruct && c.Fields.Any(f => isPart(f.Type))).Select(c => c.Id));
            while (pending.TryPop(out var next))
            {
                if (found.Add(next))
                {
                    foreach (var outer in containers[next])
                    {
                        pending.Push(outer);
                    }
                }
            }

            return found;
        }
    }

    /// <summary>Whether a value is a struct with an object or array, at any depth. It moves as an object does.</summary>
    public bool IsMovedStruct(MirType type) => type.Kind == MirTypeKind.Struct && _withOwner.Contains(type.Class);

    /// <summary>Whether a copy of a value is another share of every string and shared object in it, and allowed.</summary>
    public bool IsShared(MirType type) => type.IsCounted || (type.Kind == MirTypeKind.Struct && _withText.Contains(type.Class) && !IsMovedStruct(type));

    /// <summary>Whether each value must be released or passed on exactly once: an owner, or something with an owner or shares of strings.</summary>
    public bool IsReleased(MirType type) => type.IsOwner || IsShared(type) || IsMovedStruct(type);

    /// <summary>Whether a value owns something that must be closed, see ADR-0036. It can be null if its type says so.</summary>
    public bool IsResource(MirType type) =>
        (type.IsNullable ? type.Element! : type) is { Kind: MirTypeKind.Owner, Class: var id } && _resources.Contains(id);

    /// <summary>Whether reading a value leaves the original usable, and nothing has to count it.</summary>
    public bool IsCopied(MirType type) => type.IsCopy && !IsReleased(type);
}
