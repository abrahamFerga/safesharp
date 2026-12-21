using System;

sealed class Box { public int Value; public Box(int value) { Value = value; } }

static class Program
{
    static int Take(Box box) => box.Value;

    static int Main()
    {
        var a = new Box(1);
        int sum = Take(a);
        a = new Box(2);
        sum = sum * 10 + Take(a);
        for (int i = 3; i < 6; i++)
        {
            a = new Box(i);
            if (i == 4) continue;
            sum = sum * 10 + Take(a);
        }

        Console.WriteLine(sum);
        return sum % 100;
    }
}
