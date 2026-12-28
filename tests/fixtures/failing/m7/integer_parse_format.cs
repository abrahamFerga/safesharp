using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        Console.WriteLine("before");
        string s = "4" + n + "x";
        Console.WriteLine(int.Parse(s));
    }
}
