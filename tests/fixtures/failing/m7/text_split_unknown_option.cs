using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        Console.WriteLine("before");
        string s = "ab" + n;
        Console.WriteLine(s.Split(',', (StringSplitOptions)(n + 3)).Length);
    }
}
