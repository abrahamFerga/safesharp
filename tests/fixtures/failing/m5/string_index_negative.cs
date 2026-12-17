using System;

static class Program
{
    static int Get(int x) => x;
    static int Main()
    {
        string s = "abc";
        Console.Write("before ");
        return s[Get(-1)];
    }
}
