using System;
using System.Collections.Generic;

static class Program
{
    static int Clear(ref List<int> list)
    {
        int count = list.Count;
        list.Clear();
        return count;
    }

    static int Main()
    {
        var list = new List<int> { 7, 8, 9 };
        list.Add(Clear(ref list));
        Console.WriteLine(list.Count);
        list.Insert(0, Clear(ref list) + 10);
        Console.WriteLine(list.Count);
        list.Add(4);
        list[0] = RemoveLast(ref list);
        Console.WriteLine(list[0]);
        var stack = new Stack<int>();
        stack.Push(1);
        stack.Push(stack.Pop() + stack.Count);
        var map = new Dictionary<int, int> { { 1, 2 } };
        map.Add(1, Forget(ref map));
        Console.WriteLine(map[1]);
        return list[0] + stack.Peek();
    }

    static int RemoveLast(ref List<int> list)
    {
        int last = list[list.Count - 1];
        list.RemoveAt(list.Count - 1);
        return last;
    }

    static int Forget(ref Dictionary<int, int> map)
    {
        map.Clear();
        return 5;
    }
}
