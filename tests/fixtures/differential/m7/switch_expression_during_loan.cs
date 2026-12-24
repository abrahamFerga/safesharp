using System;
using System.Collections.Generic;
using SafeSharp;

// The object that a call needs is lent before its argument runs. The argument has a switch expression whose cases are all named,
// so it has a way out that no value can take, see ADR-0039.
sealed class Node
{
    public int V = 3;
    public string? S;
    public int[] A = new int[] { 1, 2, 3 };

    public int Add(int x) => V + x;
}

sealed class Source
{
    private Node _current = new Node();
    private int _calls;

    public Option<int> Next()
    {
        _current = new Node();
        _calls++;
        return _calls % 2 == 0 ? new None() : new Some<int>(_calls);
    }

    public Result<int, char> Read()
    {
        _current = new Node();
        _calls++;
        return _calls % 2 == 0 ? new Err<char>('e') : new Ok<int>(_calls);
    }
}

static class Program
{
    static int Main()
    {
        var nodes = new List<Node>();
        nodes.Add(new Node());
        nodes.Add(new Node());
        var source = new Source();
        for (int i = 0; i < 4; i++)
        {
            Console.WriteLine(nodes[0].Add(source.Next() switch { Some<int> x => x.Value, None => -1 }));
            nodes[1].V += source.Next() switch { Some<int> x => x.Value, None => 100 };
            int sum = nodes[0].Add(source.Read() switch { Ok<int> x => x.Value, Err<char> e => e.Error }) * nodes[1].Add(source.Next() switch { None => 1, Some<int> x => x.Value });
            nodes[1].A[i % 3] = source.Next() switch { Some<int> x => sum + x.Value, None => sum };
            nodes[0].S = source.Next() switch { Some<int> x => "c" + x.Value, None => null };
            Console.WriteLine($"{nodes[1].V} {nodes[1].A[i % 3]} {nodes[0].S}");
        }

        return 0;
    }
}
