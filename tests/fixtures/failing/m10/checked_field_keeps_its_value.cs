using System;

sealed class Box { public byte Value; }

static class Program
{
    static int Main()
    {
        var box = new Box { Value = 255 };
        checked
        {
            Console.WriteLine(box.Value);
            box.Value++;
            Console.WriteLine(box.Value);
        }

        return 0;
    }
}
