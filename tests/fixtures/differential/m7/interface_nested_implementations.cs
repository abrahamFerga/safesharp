using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Text;

interface ICounter { [Pure] int Get(); int Next(int step = 2); void Reset(ref int into, out int old, in int plus); }
interface IText { [Pure] string Text(string? prefix); string? Maybe(bool some); }
interface IMaker<T> { T Make(int n); }
interface IVisitor<T> { void Visit(in T item); }

struct Small : ICounter, IText
{
    private int _n;
    public readonly int Get() => _n;
    public int Next(int s = 5) { _n += s; return _n; }
    public void Reset(ref int into, out int old, in int plus) { old = _n; into += _n; _n = plus; }
    public string Text(string? p) => (p ?? "none") + _n.ToString();
    public string? Maybe(bool some) => some ? $"small {_n}" : null;
}

sealed class Big : ICounter, IText, IMaker<Big>
{
    private int[] _n = new int[2];
    public int Get() => _n[0];
    public int Next(int s = 7) { _n[1]++; _n[0] += s; return _n[0]; }
    public void Reset(ref int into, out int old, in int plus) { old = _n[0]; into += old; _n = new int[2]; _n[0] = plus; }
    public string Text(string? p) => $"{p}big{_n[1]}";
    public string? Maybe(bool some) => some ? "big" : null;
    public Big Make(int n) { var b = new Big(); b.Next(n); return b; }
}

struct Pair<T> : ICounter where T : unmanaged, ICounter
{
    public T A;
    public T B;
    public readonly int Get() => A.Get() * 100 + B.Get();
    public int Next(int step) { int a = A.Next(step); return a + B.Next(step: a); }
    public void Reset(ref int into, out int old, in int plus) { A.Reset(ref into, out old, in plus); B.Reset(ref into, out int o, in plus); old += o; }
}

sealed class Holder<T> : ICounter where T : ICounter
{
    private T _inner;
    public readonly int Fixed = 3;
    public Holder(T inner) { _inner = inner; }
    public int Get() => _inner.Get() + Fixed;
    public int Next(int step) => _inner.Next(step) + _inner.Next();
    public void Reset(ref int into, out int old, in int plus) => _inner.Reset(ref into, out old, in plus);
    public ref T Inner => ref _inner;
}

sealed class Fixed<T> where T : unmanaged, ICounter
{
    private readonly T _inner;
    public Fixed(T inner) { _inner = inner; }
    public int Run() => _inner.Next() * 1000 + _inner.Next() * 10 + _inner.Get();
}

struct Sum : IVisitor<Big>, IVisitor<int>, IVisitor<string>
{
    public int Total;
    public void Visit(in Big b) { Total += b.Get(); }
    public void Visit(in int i) { Total += i; }
    public void Visit(in string s) { Total += s.Length; }
}

static class Program
{
    static void Drive<T>(ref T c) where T : ICounter
    {
        int into = 1;
        int nine = 9;
        Console.WriteLine($"{c.Next()} {c.Next(3)} {c.Next(step: 4)}");
        c.Reset(ref into, out int old, in nine);
        Console.WriteLine($"{into} {old} {c.Get()}");
    }

    static int Copies<T>(in T c) where T : unmanaged, ICounter => c.Next() + c.Next() + c.Get();
    static int Value<T>(T c) where T : ICounter { c.Next(1); return c.Next(1); }

    static void Say<T>(ref T t) where T : IText
    {
        Console.WriteLine(t.Text(null) + "|" + t.Text("x") + "|" + (t.Maybe(true) ?? "?") + "|" + (t.Maybe(false) ?? "?"));
    }

    static void Each<T, V>(in List<T> items, ref V visitor) where V : IVisitor<T>
    {
        foreach (var item in items) { visitor.Visit(in item); }
    }

    static int Deep<T>(T c, int depth) where T : unmanaged, ICounter =>
        depth == 0 ? c.Next(1) : c.Next(depth) + Deep(c, depth - 1);

    static int Main()
    {
        var s = new Small();
        Drive(ref s); Say(ref s);
        var b = new Big();
        Drive(ref b); Say(ref b);
        Console.WriteLine(Value(b.Make(5)));
        Console.WriteLine($"{Copies(in s)} {s.Get()} {Value(s)} {s.Get()} {Deep(s, 4)}");
        var p = new Pair<Small> { A = s };
        Drive(ref p);
        Console.WriteLine($"{Copies(in p)} {p.Get()}");
        var pp = new Pair<Pair<Small>> { B = p };
        Drive(ref pp);
        Console.WriteLine($"{new Fixed<Pair<Small>>(p).Run()} {new Fixed<Small>(s).Run()}");
        var h = new Holder<Holder<Big>>(new Holder<Big>(new Big()));
        Drive(ref h);
        h.Inner.Inner.Next();
        Console.WriteLine($"{h.Get()} {h.Inner.Inner.Get()}");
        var hs = new Holder<Pair<Small>>(p);
        Drive(ref hs);
        hs.Inner.A.Next(2);
        Console.WriteLine(hs.Get());
        var sum = new Sum();
        var ints = new List<int> { 1, 2, 3 };
        var texts = new List<string> { "a", $"b{ints.Count}" };
        var bigs = new List<Big> { b.Make(1), b.Make(2) };
        Each(in ints, ref sum); Each(in texts, ref sum); Each(in bigs, ref sum);
        Console.WriteLine(sum.Total);
        return 0;
    }
}
