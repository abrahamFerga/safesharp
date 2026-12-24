using System;

readonly struct Left { public Left(int n) { N = n; } public int N { get; } }
readonly struct Right { public Right(char c) { C = c; } public char C { get; } }

union Hand(Left, Right, long)
{
    public static int operator +(Hand a, Hand b) => a.Weight() + b.Weight();

    public readonly int Weight() => this switch { Left l => l.N, Right r => r.C, long n => (int)n };

    public Hand Other => this is Left l ? new Right((char)l.N) : new Left(Weight());

    public void Set(int n) { if (this is not Left) { this = new Left(n); } }
}

sealed class Box
{
    public string? Name = "a";
    public Hand Hand { get; set; } = 5L;
    public readonly Hand Fixed = new Left(9);
    public Box? Next;

    public Box() { Hand = new Right('q'); }

    public Hand Take(Hand by) { var old = Hand; Hand = by; return old; }
}

static class Program
{
    static int Count(ref int calls) { calls++; return calls; }

    static string Say(ref string s, string more) { s += more; return s; }

    static bool Find(int n, out Hand hand) { hand = n > 3 ? new Left(n) : new Right('r'); return n > 2; }

    static int Loop(int n)
    {
        // A variable of a pattern in the condition of a loop gets a new value each time.
        Hand h = new Left(n);
        int sum = 0;
        while (h is Left l && l.N > 0 || sum == 0)
        {
            sum += h is Left k ? k.N : 1;
            h = new Left((h is Left m ? m.N : 1) - 1);
        }

        for (int i = 0; ; i++)
        {
            switch (i)
            {
                case 1 or 3: continue;
                case > 6: return sum;
                case < 5 and not 2: sum += 10; break;
                default: sum += 100; break;
            }

            sum++;
        }
    }

    static int Main()
    {
        int calls = 0;
        Console.WriteLine($"{Count(ref calls) is > 5 or 1 or -4} {Count(ref calls) is not (1 or 3) and < 9} {calls}");
        Console.WriteLine($"{Count(ref calls) switch { 1 => "one", 2 => "two", 3 => "three", _ => "many" }} {calls}");

        // An arm changes the variable that was tested.
        int n = 4;
        int given = n switch { 4 => n = 5, 5 => n = 6, _ => 0 };
        string s = "a";
        string text = s switch { "a" => Say(ref s, "b"), "ab" => Say(ref s, "c"), _ => "" };
        Console.WriteLine($"{given} {n} {text} {s}");
        switch (s)
        {
            case "ab" or "x": s = "x"; Console.WriteLine(s); break;
            case "y": return 1;
        }

        // Strings that only the test has.
        Console.WriteLine($"{Say(ref s, "1") is "x1" or "x2"} {Say(ref s, "2") is not "x"} {s + 1 is "x121"} {s.Substring(1) switch { "12" => s + s, _ => "" }}");
        string? none = null;
        Console.WriteLine($"{none is "a" or null} {none is not null and "a"} {(none is null or "" ? -1 : none.Length)} {none switch { null => "null", "" => "empty", _ => none }}");

        // Parts of objects, also of ones that are replaced.
        var box = new Box();
        Console.WriteLine($"{box.Name is "a" or "b"} {(box.Hand is Right r ? r.C : 'x')} {box.Fixed is Left } {box.Take(7L) is long} {box.Hand is long}");
        box.Next = new Box { Hand = new Left(3), Name = null };
        Console.WriteLine($"{(box.Next is not null && box.Next.Hand is Left inner ? inner.N : 0)} {box.Next!.Name is null} {box.Next.Hand + box.Hand}");
        box.Hand.Set(77); // Changes a copy.
        var hand = box.Hand;
        hand.Set(78);
        Console.WriteLine($"{box.Hand.Weight()} {hand.Weight()} {hand.Other is Right } {hand.Other.Weight()} {box.Fixed.Other.Weight()}");

        Console.WriteLine($"{(Find(2, out var a) ? 1 : 0)} {a.Weight()} {(Find(4, out a) ? a.Weight() : 0)} {(Find(1, out Hand b) || b is Right ? 1 : 0)}");
        Console.WriteLine(Loop(4));
        bool isBoth = a is Left x && b is Right y && x.N == 4 && y.C == 'r';
        int nested = a switch { Left l => l.N switch { > 3 => b switch { Right q => q.C, _ => 1 }, _ => 2 }, _ => 3 };
        n += a switch { Left => 10, _ => 20 };
        Console.WriteLine($"{isBoth} {nested} {n}");
        return n is >= 10 and <= 20 ? n : 0;
    }
}
