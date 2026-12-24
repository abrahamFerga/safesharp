using System;
using System.Collections.Generic;

struct Named { public string? Name; public int N; }

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Value => _value;
}

static class Program
{
    static T Same<T>(T x) => x;

    static int Main()
    {
        var list = new List<string>();
        for (int i = 0; i < 20; i++) { list.Add("item " + i); }
        list.Insert(3, "three" + 3);
        list.RemoveAt(0);
        list[5] = list[6] + "!";
        string first = list[0];
        list.Clear();
        Console.WriteLine($"{first} {list.Count}");
        for (int i = 0; i < 9; i++) { list.Add($"n{i % 4}"); }
        list.Reverse();
        Console.WriteLine($"{list.Contains("n" + 3)} {list.IndexOf("n" + 1)} {list.LastIndexOf("n1")} {list.Remove("n0")} {list.Remove("zz")}");
        foreach (string s in list) { Console.Write(s + ","); }
        var stack = new Stack<string?>();
        stack.Push(null); stack.Push(first); stack.Push("x" + first);
        Console.WriteLine($"{stack.Pop()} {stack.Peek()} {stack.Contains(null)}");
        if (stack.TryPop(out string? top)) { Console.WriteLine(top ?? "null"); }
        var queue = new Queue<string>();
        queue.Enqueue("q" + 1); queue.Enqueue("q" + 2);
        if (queue.TryDequeue(out var q)) { Console.WriteLine(q.Length); }
        var values = new Dictionary<int, string>();
        for (int i = 0; i < 9; i++) { values[i % 5] = "v" + i; }
        values.Remove(2);
        foreach (var (key, value) in values) { Console.Write($"{key}={value};"); }
        if (values.TryGetValue(3, out string? found)) { Console.WriteLine(found ?? "none"); }
        var box = new Box<string>("a" + 1);
        Console.WriteLine($"{box.Value} {Same("s" + 3)}");
        var structs = new List<Named>();
        structs.Add(new Named { Name = "z" + 1, N = 4 }); structs.Add(new Named { N = 5 });
        Console.WriteLine($"{structs[0].Name} {structs[1].Name} {structs.Contains(new Named { Name = "z1", N = 4 })}");
        var nested = new List<List<string>>();
        nested.Add(new List<string>()); nested[0].Add("deep" + 1);
        Console.WriteLine(nested[0][0]);
        return list.Count;
    }
}
