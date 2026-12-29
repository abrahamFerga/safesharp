using System;
using System.Collections.Generic;

sealed class Box { public int V; public Box(int v) { V = v; } }

struct Holder { public int N; public Box? Box; }

delegate void Out(out Box? value);

static class Program
{
    static void Do(Action a) => a();
    static void Make(int v, out Box? box) => box = v > 0 ? new Box(v) : null;
    static bool Number(int v, out int n, out string text) { n = v; text = "t" + v; return v > 1; }
    static void Text(int v, out string? text) => text = v > 0 ? "n" + v : null;
    static void Hold(int v, out Holder h) { h = new Holder { N = v, Box = new Box(v) }; }
    static int Value(in Box? b) => b == null ? -1 : b.V;

    static void Main()
    {
        Box? box = new Box(1);
        Do(() => Make(2, out box));
        Console.WriteLine(Value(in box));
        Do(() => { Make(3, out box); Make(4, out box); if (box != null) { box.V++; } });
        Console.WriteLine(Value(in box));
        Do(() => Make(0, out box));
        Console.WriteLine(Value(in box));

        int n = 5;
        string s = "s" + n;
        string? t = "t" + n;
        Do(() => { if (Number(n, out n, out s)) { n++; } Text(n, out t); });
        Console.WriteLine($"{n} {s} {t}");
        Do(() => Text(0, out t));
        Console.WriteLine(t == null);

        var stack = new Stack<Box>();
        stack.Push(new Box(7));
        stack.Push(new Box(8));
        Box? top = null;
        Func<bool> pop = () => stack.TryPop(out top);
        while (pop()) { Console.WriteLine("popped"); }
        Console.WriteLine(Value(in top));

        var map = new Dictionary<int, Box> { [1] = new Box(10), [2] = new Box(20) };
        Do(() => { map.Remove(1, out top); map.Remove(2, out top); });
        Console.WriteLine(Value(in top) + map.Count);

        var words = new Dictionary<string, int> { ["a"] = 3 };
        Do(() => Console.WriteLine(words.TryGetValue("a", out n) && !words.TryGetValue("b", out _)));
        Console.WriteLine(n);

        Out two = (out Box? b) => b = new Box(30);
        two(out var fresh);
        Do(() => two(out fresh));
        Do(() => Do(() => two(out box)));
        Console.WriteLine(Value(in fresh) + Value(in box));

        var held = new Holder();
        Do(() => { Hold(6, out held); Hold(7, out held); });
        Console.WriteLine(held.N + Value(in held.Box));
    }
}
