using System;

union U(int?, bool);

static class Program
{
    static void Main()
    {
        int? none = null; U u = new U(none); Console.WriteLine($"{u is bool}"); u = new U(true); Console.WriteLine($"{u is bool b && b}"); u = new U(3); Console.WriteLine(u switch { bool c => 1, _ => 2 });
    }
}
