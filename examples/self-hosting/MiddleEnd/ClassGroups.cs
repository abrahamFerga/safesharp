using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// The recursive classes of a program, in groups. Objects of one group can own each other in chains of any length, so freeing
// them must not need one nested call for each object. A class can also own itself through structs, so these are nodes of the graph
// as well, but never members of a group. The same is true of interfaces, which lead to every class behind them. The groups are the strongly connected components of the graph of owner fields
// (Kosaraju), without recursion, as in ClassGroups.cs of the compiler.
internal sealed class ClassGroups
{
    // For each class the first of its group, or -1, and the next one in its group, or -1.
    private readonly int[] _firsts;
    private readonly int[] _nexts;

    // For each struct or interface on a way from a class of a group to a class of the same group: the first class of that group. Otherwise -1.
    private readonly int[] _between;

    public ClassGroups(in Mir mir)
    {
        int count = mir.Classes.Count;
        _firsts = new int[count];
        _nexts = new int[count];
        _between = new int[count];
        var owned = new List<List<int>>();
        var owners = new List<List<int>>();
        for (int i = 0; i < count; i++)
        {
            _firsts[i] = -1;
            _nexts[i] = -1;
            _between[i] = -1;
            owned.Add(new List<int>());
            owners.Add(new List<int>());
        }

        for (int i = 0; i < count; i++)
        {
            var type = mir.Classes[i];
            for (int f = 0; f < type.FieldCount; f++)
            {
                Connect(i, Part(in mir, mir.Fields[type.FirstField + f].Type), ref owned, ref owners);
            }

            for (int n = 0; n < type.ImplementerCount; n++)
            {
                Connect(i, mir.Implementers[type.FirstImplementer + n], ref owned, ref owners);
            }
        }

        var finished = new List<int>();
        var visited = new bool[count];
        for (int i = 0; i < count; i++)
        {
            Visit(i, in owned, ref visited, ref finished);
        }

        visited = new bool[count];
        for (int i = finished.Count - 1; i >= 0; i--)
        {
            var members = new List<int>();
            Visit(finished[i], in owners, ref visited, ref members);
            if (members.Count > 1 || (members.Count == 1 && owned[members[0]].Contains(members[0])))
            {
                members.Sort();
                AddGroup(in members, in mir, ref _firsts, ref _nexts, ref _between);
            }
        }
    }

    private static void Connect(int owner, int part, ref List<List<int>> owned, ref List<List<int>> owners)
    {
        if (part >= 0 && !owned[owner].Contains(part))
        {
            owned[owner].Add(part);
            owners[part].Add(owner);
        }
    }

    private static bool IsBetween(ClassInfo type) => type.IsStruct || type.IsInterface;

    private static void AddGroup(in List<int> members, in Mir mir, ref int[] firsts, ref int[] nexts, ref int[] between)
    {
        int first = -1;
        int last = -1;
        foreach (int member in members)
        {
            if (IsBetween(mir.Classes[member]))
            {
                continue;
            }

            if (first < 0)
            {
                first = member;
            }
            else
            {
                nexts[last] = member;
            }

            firsts[member] = first;
            last = member;
        }

        foreach (int member in members)
        {
            if (IsBetween(mir.Classes[member]))
            {
                between[member] = first;
            }
        }
    }

    // Adds everything that can be reached and was not visited yet, each node after those that it leads to.
    private static void Visit(int start, in List<List<int>> next, ref bool[] visited, ref List<int> finished)
    {
        if (visited[start])
        {
            return;
        }

        visited[start] = true;
        var path = new Stack<int>();
        var positions = new Stack<int>();
        path.Push(start);
        positions.Push(0);
        while (path.TryPop(out int node))
        {
            int position = positions.Pop();
            if (position == next[node].Count)
            {
                finished.Add(node);
                continue;
            }

            path.Push(node);
            positions.Push(position + 1);
            int target = next[node][position];
            if (!visited[target])
            {
                visited[target] = true;
                path.Push(target);
                positions.Push(0);
            }
        }
    }

    public bool IsRecursive(int type) => _firsts[type] >= 0;

    // The first class of the group of a recursive class. After each class comes the one that Next gives, until it gives -1.
    public int First(int type) => _firsts[type];

    public int Next(int type) => _nexts[type];

    // The first class of the group that a struct or interface stands between, or -1 if no way through it leads back to where it came
    // from.
    public int FirstAround(int type) => _between[type];

    // Whether a field is a struct that leads back to the group with this first class, or has objects behind such an interface, so
    // that the objects of the group in it must go to its lists. The same for an array of these. From any other struct or interface, no way leads to the group.
    public bool LeadsBack(in Mir mir, int field, int first)
    {
        int part = Part(in mir, field);
        return part >= 0 && _between[part] == first;
    }

    private static int Part(in Mir mir, int type)
    {
        int inner = Innermost(in mir, type);
        return mir.KindOf(inner) == TypeKind.Struct ? mir.Types[inner].Class : OwnedClass(in mir, inner);
    }

    // What a field has, without '?': the type itself, or for an array that of the elements, at any depth.
    public static int Innermost(in Mir mir, int type)
    {
        while (mir.IsNullable(type) || mir.KindOf(type) == TypeKind.Array)
        {
            type = mir.ElementOf(type);
        }

        return type;
    }

    // The class of the objects that a field of this type can own, also as the elements of an array, or -1.
    public static int OwnedClass(in Mir mir, int type)
    {
        int inner = Innermost(in mir, type);
        return mir.KindOf(inner) is TypeKind.Owner or TypeKind.Shared ? mir.Types[inner].Class : -1;
    }
}
