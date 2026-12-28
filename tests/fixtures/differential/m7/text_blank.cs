using System;

sealed class Node
{
    public string? Name;
}

static class Program
{
    static int Length(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return -1;
        }

        return text.Length;
    }

    static string? Find(int n) => n % 2 == 0 ? null : "  " + n;

    static void Main()
    {
        Console.WriteLine($"{Length(null)} {Length("")} {Length(" \t\u00a0\u3000")} {Length("\u200b")} {Length(" a" + 1)}");
        var node = new Node();
        for (int i = 0; i < 4; i++)
        {
            bool isBlank = string.IsNullOrWhiteSpace(Find(i));
            Console.Write(isBlank);
            if (!string.IsNullOrWhiteSpace(node.Name) && node.Name.Trim().StartsWith('n'))
            {
                Console.Write(node.Name.Trim().ToUpper());
            }

            node.Name = i == 1 ? null : " name" + i;
        }

        Console.WriteLine();
        string? given = Find(3);
        if (given != null)
        {
            Console.WriteLine(given.Trim().PadLeft(3, '0'));
        }

        Console.WriteLine(Find(5)!.TrimStart().Replace("5", "five").Split('v').Length);
    }
}
