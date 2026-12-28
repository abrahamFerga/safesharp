using System;

static class Program
{
    static string? Find(int n) => n > 0 ? null : "a";

    static void Main()
    {
        int n = 1;
        string? s = Find(n);
        if (string.IsNullOrWhiteSpace(s))
        {
            Console.WriteLine(s.Length);
        }
    }
}
