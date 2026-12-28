using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        string?[] texts = { null, "", "a", "A", "b" + n, "ab", "a\0", "\0\0", "\ud801\udc28", "\uff41", "é" };
        for (int i = 0; i < texts.Length; i++)
        {
            string? a = texts[i];
            foreach (string? b in texts)
            {
                Console.Write($"{string.Compare(a, b)},{string.CompareOrdinal(a, b)},{string.Compare(a, b, true)},{string.Compare(a, b, StringComparison.Ordinal)},{string.Compare(a, b, StringComparison.OrdinalIgnoreCase)} ");
                if (a != null)
                {
                    Console.Write(a.CompareTo(b));
                }

                Console.Write(' ');
            }

            Console.WriteLine();
        }

        string s = "b" + n;
        Console.WriteLine(s.CompareTo(s = "a") + s);
        Console.WriteLine(s.CompareTo(null));
    }
}
