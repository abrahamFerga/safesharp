using System;

enum Level { Low, Middle, High }

static class Program
{
    static string Name(int value)
    {
        switch (value)
        {
            case 1:
                return "one";
            case 2:
            case 3:
                return "few";
            default:
                return "many";
            case -1:
                return "minus one";
        }
    }

    static int Kind(string word)
    {
        switch (word)
        {
            case "": return 0;
            case "add": return 1;
            case "adder": return 2;
            case "Add": return 3;
        }

        return -1;
    }

    static char Grade(Level level)
    {
        char result;
        switch (level)
        {
            case Level.High: result = 'A'; break;
            case Level.Low: result = 'C'; break;
            default: result = 'B'; break;
        }

        return result;
    }

    static int Vowels(string text)
    {
        int count = 0;
        foreach (char c in text)
        {
            switch (c)
            {
                case 'a': case 'e': case 'i': case 'o': case 'u':
                    break;
                case '.':
                    return count;
                default:
                    continue;
            }

            count++;
        }

        return count * 100;
    }

    static int Main()
    {
        for (int i = -1; i < 5; i++) Console.WriteLine(Name(i));
        Console.WriteLine($"{Kind("")} {Kind("add")} {Kind("adder")} {Kind("Add")} {Kind("ad")}");
        Console.WriteLine($"{Grade(Level.High)}{Grade(Level.Middle)}{Grade(Level.Low)}{Grade((Level)9)}");
        Console.WriteLine($"{Vowels("education. aeiou")} {Vowels("rhythm")} {Vowels("queue")}");

        int n = 0;
        do
        {
            n++;
            if (n == 2) continue;
            if (n == 5) break;
            Console.Write(n);
        }
        while (n < 10);
        Console.WriteLine();

        for (int i = 0, j = 10; i < j; i += 2, j--) Console.Write($"{i}:{j} ");
        Console.WriteLine();

        int rounds = 0;
        for (; ; )
        {
            if (++rounds > 3) break;
        }

        Console.WriteLine(rounds);
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                if (j == i) continue;
                if (j > 2) break;
                Console.Write(i * 10 + j);
                Console.Write(' ');
            }
        }

        Console.WriteLine();
        bool flag = true;
        switch (flag) { case true: Console.WriteLine("yes"); break; case false: Console.WriteLine("no"); break; }
        switch (n) { }
        switch (n) { default: Console.WriteLine("default"); break; }
        while (n > 0) if (n % 2 == 0) n /= 2; else n = n - 1;
        Console.WriteLine(n);
        int x = n == 0 ? n > 1 ? 1 : 2 : 3;
        return x;
    }
}
