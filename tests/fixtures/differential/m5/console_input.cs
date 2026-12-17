using System;

static class Program
{
    static int Main()
    {
        int lines = 0, sum = 0, number = 0;
        bool inNumber = false;
        for (int c = Console.Read(); c != -1; c = Console.Read())
        {
            if (c >= '0' && c <= '9') { number = number * 10 + (c - '0'); inNumber = true; continue; }
            if (inNumber) { sum += number; number = 0; inNumber = false; }
            if (c == '\n') lines++;
            else Console.Write($"<{c}>");
        }

        if (inNumber) sum += number;
        Console.WriteLine();
        Console.WriteLine($"{lines} {sum} {Console.Read()}");
        return sum;
    }
}
