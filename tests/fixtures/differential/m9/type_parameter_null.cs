using System;
using System.Collections.Generic;

sealed class Box<T>
{
    private T? _v;
    public Box(T? v) { _v = v; }
    public bool Has => _v != null;
    public bool Agrees(T? o) { if (_v is null && o is null) { return true; } return !(_v == null) && o != null; }
    public T Get() { if (_v == null) { throw new InvalidOperationException("empty"); } return _v!; }
}
static class Q
{
    public static string All<T>(T? v) => $"{v == null} {v != null} {v is null} {v is not null} {null == v}";
    public static T Need<T>(T? v) => v ?? throw new InvalidOperationException("none");
    public static T Or<T>(T? v, T other) { if (v is null) { return other; } return v; }
}
sealed class Item { public int V; public Item(int v) { V = v; } }

static class Program
{
    static void Main()
    {
        int? none = null; int? some = 3; (int, int)? pair = null;
        Console.WriteLine(Q.All<int?>(none)); Console.WriteLine(Q.All<int?>(some)); Console.WriteLine(Q.All<(int, int)?>(pair)); Console.WriteLine(Q.All(3)); Console.WriteLine(Q.All<string>(null)); Console.WriteLine(Q.All("a"));
        var a = new Box<int?>(null); var b = new Box<int?>(3); Console.WriteLine($"{a.Has} {b.Has} {a.Agrees(null)} {a.Agrees(4)} {b.Agrees(4)} {b.Agrees(null)} {b.Get() == 3}");
        Console.WriteLine($"{Q.Need<int?>(some) == 3} {Q.Need(4)} {Q.Need("a" + 1)} {Q.Need(new Item(5)).V} {Q.Or<int?>(none, 7) == 7} {Q.Or<int?>(some, 7) == 3}");
        var list = new List<int?> { null, 1, null }; Console.WriteLine($"{list.IndexOf(null)} {list.LastIndexOf(null)} {list.Contains(null)} {list.Remove(null)} {list.Count}");
    }
}
