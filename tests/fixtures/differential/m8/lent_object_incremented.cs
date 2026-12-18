using System;
using System.Collections.Generic;

struct Pair
{
    private int _v;

    public int Prop { get { return _v; } set { _v = value; } }
}

sealed class Cell
{
    private int _v;
    public Pair S;
    public List<int> Items = new List<int> { 4 };
    public Dictionary<int, int> Map = new Dictionary<int, int> { [3] = 40 };

    public int this[int i] { get { return _v + i; } set { _v = value - i; } }

    public int P { get { return _v; } set { _v = value; } }
}

sealed class Shelf
{
    public Cell C = new Cell();

    public Cell Get() => C;

    public List<int> List() => C.Items;

    public Dictionary<int, int> GetMap() => C.Map;
}

static class Program
{
    static int Main()
    {
        var s = new Shelf();
        s.Get()[0]++;
        s.Get().P++;
        s.Get().S.Prop++;
        s.Get().Items[0]++;
        s.List()[0]++;
        var x = s.Get();
        x.P++;
        x.S.Prop--;
        x[1] += 2;
        var m = s.GetMap();
        m[3]++;
        Console.WriteLine($"{s.C.P} {s.C.S.Prop} {s.C.Items[0]} {s.C.Map[3]}");
        return 0;
    }
}
