using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Backend.LLVM;

/// <summary>
/// The recursive classes of a program, in groups. Objects of one group can own each other in chains of any length, so
/// freeing them must not need one nested call for each object, see ADR-0014. A class can also own itself through structs
/// (ADR-0030), also those in an array (ADR-0054), so these are nodes of the graph as well. But they are never the members of a group,
/// because a struct is a part of its container and nothing frees it by itself. The same is true of an interface (ADR-0051): it leads
/// to every class behind it.
/// </summary>
internal sealed class ClassGroups
{
    private readonly Dictionary<ClassId, ImmutableArray<MirClass>> _groups = [];

    /// <summary>For each struct or interface on a way from a class of a group to a class of the same group: that group.</summary>
    private readonly Dictionary<ClassId, ImmutableArray<MirClass>> _between = [];

    /// <summary>The strongly connected components of the graph of owner fields (Kosaraju), without recursion.</summary>
    public ClassGroups(MirProgram program)
    {
        var classes = program.Classes;
        int[][] owned = [.. classes.Select(c => (c.Implementers ?? [.. c.Fields.Select(f => Part(f.Type)).OfType<ClassId>()]).Select(id => id.Index).Distinct().ToArray())];
        var owners = classes.Select(_ => new List<int>()).ToArray();
        for (int i = 0; i < owned.Length; i++)
        {
            foreach (int part in owned[i])
            {
                owners[part].Add(i);
            }
        }

        var finished = new List<int>();
        var visited = new bool[classes.Length];
        for (int i = 0; i < classes.Length; i++)
        {
            Visit(i, n => owned[n], visited, finished);
        }

        visited = new bool[classes.Length];
        foreach (int start in finished.AsEnumerable().Reverse())
        {
            var members = new List<int>();
            Visit(start, n => owners[n], visited, members);
            if (members.Count > 1 || (members is [var only] && owned[only].Contains(only)))
            {
                ImmutableArray<MirClass> group = [.. members.Order().Select(m => classes[m]).Where(c => !IsBetween(c))];
                foreach (var type in members.Select(m => classes[m]))
                {
                    (IsBetween(type) ? _between : _groups).Add(type.Id, group);
                }
            }
        }
    }

    private static bool IsBetween(MirClass type) => type.IsStruct || type.IsInterface;

    public bool IsRecursive(MirClass type) => _groups.ContainsKey(type.Id);

    /// <summary>The group of a recursive class, always in the same order.</summary>
    public ImmutableArray<MirClass> GroupOf(MirClass type) => _groups[type.Id];

    /// <summary>The group that a struct or interface stands between, or null if no way through it leads back to where it came from.</summary>
    public ImmutableArray<MirClass>? GroupAround(MirClass type) => _between.TryGetValue(type.Id, out var group) ? group : null;

    /// <summary>
    /// Whether a field is a struct that leads back to this group, or has objects behind such an interface, so that the objects of the
    /// group in it must go to its lists. From any other struct or interface, no way leads to the group.
    /// </summary>
    /// <param name="field">For an array: the type of its elements, see <see cref="Innermost"/>.</param>
    public bool LeadsBack(MirType field, ImmutableArray<MirClass> group) =>
        Part(field) is { } part && _between.TryGetValue(part, out var own) && own[0] == group[0];

    private static ClassId? Part(MirType type) =>
        Innermost(type) is { Kind: MirTypeKind.Struct or MirTypeKind.Owner or MirTypeKind.Shared } part ? part.Class : null;

    /// <summary>What a field has, without <c>?</c>: the type itself, or for an array that of the elements, at any depth.</summary>
    public static MirType Innermost(MirType type)
    {
        while (type is { IsNullable: true } or { Kind: MirTypeKind.Array })
        {
            type = type.Element!;
        }

        return type;
    }

    /// <summary>The class of the objects that a field of this type can own, also as the elements of an array.</summary>
    public static ClassId? OwnedClass(MirType type) =>
        Innermost(type) is { Kind: MirTypeKind.Owner or MirTypeKind.Shared } owner ? owner.Class : null;

    /// <summary>Adds everything that can be reached and was not visited yet, each node after those that it leads to.</summary>
    private static void Visit(int start, Func<int, IEnumerable<int>> next, bool[] visited, List<int> finished)
    {
        if (visited[start])
        {
            return;
        }

        visited[start] = true;
        var path = new Stack<(int Node, IEnumerator<int> Next)>([(start, next(start).GetEnumerator())]);
        while (path.TryPeek(out var top))
        {
            if (!top.Next.MoveNext())
            {
                finished.Add(top.Node);
                path.Pop();
            }
            else if (!visited[top.Next.Current])
            {
                visited[top.Next.Current] = true;
                path.Push((top.Next.Current, next(top.Next.Current).GetEnumerator()));
            }
        }
    }
}
