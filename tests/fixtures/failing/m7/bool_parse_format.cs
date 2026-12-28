using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        Console.WriteLine("before");
        string s = "true" + n;
        Console.WriteLine(bool.Parse(s));
    }
}
