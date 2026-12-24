using System;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        var a = new string?[2];
        return a[2] switch { _ => 3 };
    }
}
