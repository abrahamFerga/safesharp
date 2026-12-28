using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        Console.WriteLine("before");
        string s = "25" + (n + 5);
        Console.WriteLine(byte.Parse(s));
    }
}
