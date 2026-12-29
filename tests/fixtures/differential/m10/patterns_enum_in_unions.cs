using System;

enum Why { Low, High }

union U(int, bool, Why);

static class Program
{
    static int Switched(U u) => u switch { Why and Why.High => 1, bool and true => 3, _ => 2 };

    static int Constant(U u) => u is int and 1 ? 1 : 2;

    static int Relation(U u) => u is int and > 3 ? 1 : 2;

    static int NotHigh(U u) => u is Why and not Why.High ? 1 : 2;

    static void Show(U u)
    {
        Console.WriteLine($"{Switched(u)} {Constant(u)} {Relation(u)} {NotHigh(u)}");
    }

    static int Main()
    {
        Show(5);
        Show(1);
        Show(0);
        Show(true);
        Show(false);
        Show(Why.High);
        Show(Why.Low);
        return 0;
    }
}
