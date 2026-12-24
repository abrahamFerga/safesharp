using System.Collections.Immutable;

namespace SafeSharp.IR;

/// <summary>
/// Which types have shares of strings: strings, and structs with one in a field, at any depth, see ADR-0027. A mark on the
/// struct itself could be wrong, and the verifier would then accept a copy that counts nothing, so this looks at the fields.
/// It also knows which classes are resources.
/// </summary>
public sealed class SharedValues
{
    private readonly HashSet<ClassId> _structs = [];
    private readonly HashSet<ClassId> _resources;

    /// <param name="classes">Can be invalid: a struct that contains itself or something unknown ends no loop.</param>
    public SharedValues(ImmutableArray<MirClass> classes)
    {
        _resources = [.. classes.Where(c => c.IsResource).Select(c => c.Id)];
        var containers = classes.Where(c => c.IsStruct)
            .SelectMany(c => c.Fields.Where(f => f.Type.Kind == MirTypeKind.Struct).Select(f => (Inner: f.Type.Class, Outer: c.Id)))
            .ToLookup(p => p.Inner, p => p.Outer);
        var pending = new Stack<ClassId>(classes.Where(c => c.IsStruct && c.Fields.Any(f => f.Type.IsText)).Select(c => c.Id));
        while (pending.TryPop(out var next))
        {
            if (_structs.Add(next))
            {
                foreach (var outer in containers[next])
                {
                    pending.Push(outer);
                }
            }
        }
    }

    /// <summary>Whether a copy of a value is another share of every string in it.</summary>
    public bool IsShared(MirType type) => type.IsText || (type.Kind == MirTypeKind.Struct && _structs.Contains(type.Class));

    /// <summary>Whether each value must be released or passed on exactly once: an owner, or something with shares of strings.</summary>
    public bool IsReleased(MirType type) => type.IsOwner || IsShared(type);

    /// <summary>Whether a value owns something that must be closed, see ADR-0036. It can be null if its type says so.</summary>
    public bool IsResource(MirType type) =>
        (type.IsNullable ? type.Element! : type) is { Kind: MirTypeKind.Owner, Class: var id } && _resources.Contains(id);

    /// <summary>Whether reading a value leaves the original usable, and nothing has to count it.</summary>
    public bool IsCopied(MirType type) => type.IsCopy && !IsShared(type);
}
