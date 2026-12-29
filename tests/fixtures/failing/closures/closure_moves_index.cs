using System;

static class Program
{
    static void Main()
    {
        // The compiler must not conclude from the condition that the index is right.
        var numbers = new int[4];
        for (int i = 0; i < numbers.Length; i++)
        {
            Console.WriteLine(i);
            Action skip = () => i += 100;
            skip();
            numbers[i] = 1;
        }

        Console.WriteLine("not reached");
    }
}
