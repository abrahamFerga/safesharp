using System;
using System.Collections.Generic;

// Whether a struct moves depends on types that can be declared before it, after it or around it. Each group has another order.
struct Outer1 { public Middle1 Middle; public int Count; }
struct Middle1 { public Inner1 Inner; public string? Name; }
struct Inner1 { public Node1? Node; }
sealed class Node1 { public int Value; public Outer1 Next; }

struct Inner2 { public Node2? Node; }
struct Outer2 { public Middle2 Middle; public int Count; }
sealed class Node2 { public int Value; public Outer2 Next; }
struct Middle2 { public Inner2 Inner; public string? Name; }

sealed class Node3 { public int Value; public Outer3 Next; }
struct Middle3 { public Inner3 Inner; public string? Name; }
struct Inner3 { public Node3? Node; }
struct Outer3 { public Middle3 Middle; public int Count; }

static class Program
{
    static Outer1 Make1(int n)
    {
        if (n == 0) { return default; }
        var node = new Node1 { Value = n, Next = Make1(n - 1) };
        return new Outer1 { Middle = new Middle1 { Inner = new Inner1 { Node = node }, Name = "a" + n }, Count = n };
    }

    static Outer2 Make2(int n)
    {
        if (n == 0) { return default; }
        var node = new Node2 { Value = n, Next = Make2(n - 1) };
        return new Outer2 { Middle = new Middle2 { Inner = new Inner2 { Node = node }, Name = "b" + n }, Count = n };
    }

    static Outer3 Make3(int n)
    {
        if (n == 0) { return default; }
        var node = new Node3 { Value = n, Next = Make3(n - 1) };
        return new Outer3 { Middle = new Middle3 { Inner = new Inner3 { Node = node }, Name = "c" + n }, Count = n };
    }

    static Outer4 Make4(int n)
    {
        if (n == 0) { return default; }
        var node = new Node4 { Value = n, Next = Make4(n - 1) };
        return new Outer4 { Middle = new Middle4 { Inner = new Inner4 { Node = node }, Name = "d" + n }, Count = n };
    }

    static int Main()
    {
        var a = Make1(3);
        var b = a;
        a = b.Middle.Inner.Node!.Next;
        b.Middle.Inner.Node.Next = default;
        Console.WriteLine($"{a.Count} {a.Middle.Name} {b.Count} {b.Middle.Name} {b.Middle.Inner.Node.Value}");

        var c = Make2(3);
        var d = c;
        c = d.Middle.Inner.Node!.Next;
        d.Middle.Inner.Node.Next = default;
        Console.WriteLine($"{c.Count} {c.Middle.Name} {d.Count} {d.Middle.Name} {d.Middle.Inner.Node.Value}");

        var e = Make3(3);
        var f = e;
        e = f.Middle.Inner.Node!.Next;
        f.Middle.Inner.Node.Next = default;
        Console.WriteLine($"{e.Count} {e.Middle.Name} {f.Count} {f.Middle.Name} {f.Middle.Inner.Node.Value}");

        var g = Make4(3);
        var h = g;
        g = h.Middle.Inner.Node!.Next;
        h.Middle.Inner.Node.Next = default;
        Console.WriteLine($"{g.Count} {g.Middle.Name} {h.Count} {h.Middle.Name} {h.Middle.Inner.Node.Value}");

        var list = new ListOfNumbers();
        list.Numbers.Items = new List<int> { 1, 2 };
        var numbers = list.Numbers;
        list.Numbers = default;
        Console.WriteLine($"{numbers.Items!.Count} {list.Numbers.Items == null}");
        return 0;
    }
}

struct Outer4 { public Middle4 Middle; public int Count; }
struct Inner4 { public Node4? Node; }
struct Middle4 { public Inner4 Inner; public string? Name; }
sealed class Node4 { public int Value; public Outer4 Next; }

sealed class ListOfNumbers { public Numbers Numbers; }
struct Numbers { public List<int>? Items; }
