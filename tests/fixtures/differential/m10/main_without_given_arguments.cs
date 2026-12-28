using System;

static class Program
{
    static int Main(string[] args)
    {
        int sum = args.Length;
        foreach (string text in args)
        {
            sum += text.Length;
        }

        args = new[] { "a", "bc" };
        Console.WriteLine(sum + args[1]);
        return args.Length;
    }
}
