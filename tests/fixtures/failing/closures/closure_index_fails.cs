using System;

static class Program
{
    static void Repeat(Action<int> action, int times)
    {
        for (int i = 0; i < times; i++)
        {
            action(i);
        }
    }

    static void Main()
    {
        var numbers = new int[] { 1, 2, 3 };
        Repeat(i => { numbers[i] *= 2; Console.WriteLine(numbers[i]); }, 4);
        Console.WriteLine("not reached");
    }
}
