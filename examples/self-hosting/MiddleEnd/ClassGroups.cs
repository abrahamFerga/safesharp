using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// The recursive classes of a program, in groups. Objects of one group can own each other in chains of any length, so freeing
// them must not need one nested call for each object. These are the strongly connected components of the graph of owner fields
// (Kosaraju), without recursion, as in ClassGroups.cs of the compiler.
internal sealed class ClassGroups
{
    // For each class the first of its group, or -1, and the next one in its group, or -1.
    private readonly int[] _firsts;
    private readonly int[] _nexts;

    public ClassGroups(in Mir mir)
    {
        int count = mir.Classes.Count;
        _firsts = new int[count];
        _nexts = new int[count];
        var owned = new List<List<int>>();
        var owners = new List<List<int>>();
        for (int i = 0; i < count; i++)
        {
            _firsts[i] = -1;
            _nexts[i] = -1;
            owned.Add(new List<int>());
            owners.Add(new List<int>());
        }

        for (int i = 0; i < count; i++)
        {
            var type = mir.Classes[i];
            for (int f = 0; f < type.FieldCount; f++)
            {
                int part = OwnedClass(in mir, mir.Fields[type.FirstField + f].Type);
                if (part >= 0 && !owned[i].Contains(part))
                {
                    owned[i].Add(part);
                    owners[part].Add(i);
                }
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
                for (int m = 0; m < members.Count; m++)
                {
                    _firsts[members[m]] = members[0];
                    _nexts[members[m]] = m + 1 < members.Count ? members[m + 1] : -1;
                }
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

    // The class of the objects that a field of this type can own, also as the elements of an array, or -1.
    public static int OwnedClass(in Mir mir, int type)
    {
        while (mir.IsNullable(type) || mir.KindOf(type) == TypeKind.Array)
        {
            type = mir.ElementOf(type);
        }

        return mir.KindOf(type) == TypeKind.Owner ? mir.Types[type].Class : -1;
    }
}
