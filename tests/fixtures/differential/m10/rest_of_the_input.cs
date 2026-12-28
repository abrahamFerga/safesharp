using System;

static class Program
{
    static int Main()
    {
        Console.WriteLine(Console.ReadLine() ?? "none");
        Console.WriteLine((char)Console.Read());
        string rest = Console.In.ReadToEnd();
        Console.WriteLine(rest.Length);
        foreach (char c in rest)
        {
            Console.Write((int)c);
            Console.Write(' ');
        }

        Console.WriteLine(Console.In.ReadToEnd().Length + Console.Read());
        return Console.ReadLine() == null ? 0 : 1;
    }
}
