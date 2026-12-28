using System;

static class Program
{
    static ReadOnlySpan<char> Pick(ReadOnlySpan<char> a, ReadOnlySpan<char> b, bool first)
    {
        if (first)
        {
            return a;
        }

        a = b;
        return a.Slice(0, 1);
    }

    static ReadOnlySpan<int> Primes => [2, 3, 5, 7];

    static ReadOnlySpan<byte> Magic => "PK\u0003"u8;

    static int Count(ReadOnlySpan<int> s, int at) => at >= s.Length ? 0 : s[at] + Count(s, at + 1);

    static int Early(ReadOnlySpan<int> s)
    {
        foreach (int x in s)
        {
            string text = x.ToString();
            ReadOnlySpan<char> t = text;
            if (t.Length > 1)
            {
                return x;
            }

            if (x == 3)
            {
                continue;
            }

            if (t[0] == '9')
            {
                break;
            }
        }

        return -1;
    }

    static string Join(ReadOnlySpan<string> parts)
    {
        string all = "";
        foreach (string part in parts)
        {
            all += part + ";";
        }

        return all;
    }

    static int Main()
    {
        string name = 12.ToString() + "abc";
        Console.WriteLine(Pick(name, "xyz", true).ToString());
        Console.WriteLine(Pick(name, "xyz", false).ToString());
        Console.WriteLine(Pick(name.AsSpan(2), name.AsSpan(1, 2), name.Length > 100).ToString());
        Console.WriteLine(Primes.Length + Magic.Length + Magic[2]);
        Console.WriteLine(Count(Primes, 0));
        Console.WriteLine(Early([1, 3, 12]));
        Console.WriteLine(Early([1, 9, 12]));
        Console.WriteLine(Join(["a", name, "c" + name]));
        Console.WriteLine(Join([]));
        Console.WriteLine(Join(new string[] { "q" }));
        for (int n = 0; n < 3; n++)
        {
            ReadOnlySpan<char> digits = n == 1 ? "one" : n == 2 ? name : n.ToString();
            Console.WriteLine(digits.Length);
            Span<int> room = n < 2 ? stackalloc int[4] : new int[8];
            room[n] = 1;
            Console.WriteLine(room.IndexOf(1) + room.Length);
        }

        int[] a = { 1, 2, 3 };
        int[] b = { 4 };
        ReadOnlySpan<int> one = a.Length > b.Length ? a : b;
        Console.WriteLine(one[0] + a[1] + b[0]);
        ReadOnlySpan<int> s = a;
        a = b;
        Console.WriteLine(a.Length);
        Span<char> made = new char[3];
        made.Fill('-');
        made[1] = 'o';
        Console.WriteLine(new string(made));
        Console.WriteLine($"[{made.ToString()}]");
        string none = "";
        Console.WriteLine(none.AsSpan().IsEmpty);
        Console.WriteLine(none.AsSpan(0).Length);
        Console.WriteLine(new string(none.AsSpan()).Length);
        return 0;
    }
}
