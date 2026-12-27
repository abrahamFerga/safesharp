using System;

// In C#, the variable of a pattern is a copy. A change of it is only seen in the variable, so here it takes the case out of the union.
sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Good
{
    public Node? Value;
    public int Count;
    public string? Name;
    private int _code;
    public Good(Node? value, int count, string? name) { Value = value; Count = count; Name = name; _code = 0; }
    public int Code { readonly get => _code; set => _code = value * 2; }
    public int Automatic { get; set; }
    public void Bump() { Count++; }
    public void BumpTwice() { Bump(); this.Bump(); }
    public void Set(Node? value) { Value = value; }
    public void Restart() { this = new Good(null, 0, "restarted"); }
    public int Sum() => Count + (Value == null ? 0 : Value.Value) + _code * 1000 + Automatic * 100000;
}

struct Bad { public int Code; public Bad(int code) { Code = code; } }

union Outcome(Good, Bad, Node);

static class Program
{
    static Outcome Make(int value) => new Good(new Node(value), value, "made");

    static void Widen(ref Good good) { good.Count += 100; }

    static void Fill(out Good good) { good = new Good(new Node(70), 7, "filled"); }

    static void Exchange(ref Node? value) { value = value == null ? new Node(1) : null; }

    static int Change(Outcome outcome, int how)
    {
        if (outcome is not Good good) { return -1; }
        switch (how)
        {
            case 0: good.Count = 11; break;
            case 1: good.Bump(); break;
            case 2: good.BumpTwice(); break;
            case 3: good.Set(null); break;
            case 4: good.Value = new Node(500); break;
            case 5: Widen(ref good); break;
            case 6: Fill(out good); break;
            case 7: Exchange(ref good.Value); break;
            case 8: good = new Good(new Node(40), 4, null); break;
            case 9: good.Restart(); break;
            case 10: good.Code = 3; break;
            case 11: good.Automatic += 2; break;
            case 12: good.Name += "!"; break;
            case 13:
                ref Good same = ref good;
                same.Count = 77;
                break;
            default: break;
        }

        return good.Sum() * 100 + (good.Name ?? "").Length;
    }

    static int ChangeObject(Outcome outcome)
    {
        if (outcome is not Node node) { node = new Node(8); }
        node.Value++;
        if (node.Value > 10) { node = new Node(node.Value * 2); }
        return node.Value;
    }

    static int Compared(Outcome outcome)
    {
        int count = 0;
        if (outcome is Good good)
        {
            good.Count++;
            good.Value!.Value = 2;
            count = good.Count;
            outcome = new Bad(good.Value.Value);
        }

        return outcome is Bad bad ? count * 10 + bad.Code : -1;
    }

    static void Main()
    {
        for (int i = 0; i < 15; i++) { Console.WriteLine($"{i} {Change(Make(i + 1), i)}"); }
        Console.WriteLine(Change(new Bad(1), 0));
        Console.WriteLine($"{ChangeObject(new Bad(1))} {ChangeObject(new Node(3))} {ChangeObject(new Node(20))}");
        Console.WriteLine($"{Compared(Make(5))} {Compared(new Bad(3))}");
    }
}
