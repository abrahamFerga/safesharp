using System;

sealed class Box { }

static class Program
{
    static void Main()
    {
        int n = 1;
        Box?[] a = { new Box() };
        Array.Reverse(a);
    }
}
