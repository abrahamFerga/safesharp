using System;

sealed class List { public int[] Items = new int[2]; public int Count; public void Add(int x) { Items[Count] = x; Count++; } }

static class Program
{
    static int Main()
    {
        var a = new List(); for (int i = 2; i >= 0; i--) { var b = new List(); b.Add(10 / i); Console.Write(i); } return 0;
    }
}
