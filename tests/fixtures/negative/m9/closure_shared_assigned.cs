using System;
using SafeSharp;

static class Program
{
    static void Take(Shared<string> text)
    {
        Console.WriteLine(text.Value);
    }

    static int Main()
    {
        var text = new Shared<string>("a");
        Action show = () => Console.WriteLine(text.Value);
        text = new Shared<string>("b");
        show();
        Take(text);
        return 0;
    }
}
