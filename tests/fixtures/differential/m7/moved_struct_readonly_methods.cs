using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
    public void Double() { Value *= 2; }
}

struct Card
{
    public Node? Node;
    public string? Name;
    private int _count;

    public Card(int value, string name) { Node = new Node(value); Name = name; _count = 0; }

    public readonly bool HasNode => Node != null;
    public readonly int Value => Node == null ? 0 : Node.Value;
    public int Count { readonly get => _count; set => _count = value; }
    public readonly int this[int i] => Value * i;
    public readonly string Show(string before) => before + Name + Value + "x" + _count;
    public readonly int Both(in Card other) => Value * 100 + other.Value;
    public void Increase() { _count++; }
}

readonly struct Pair
{
    public readonly Card First;
    public Card Second { get; }
    public Pair(Card first, Card second) { First = first; Second = second; }
    public int Sum() => First.Value + Second.Value;
}

sealed class Table
{
    private readonly Card _card;
    private readonly Pair _pair;
    public Card Open { get; set; }

    public Table(Card card, Pair pair) { _card = card; _card.Increase(); _pair = pair; }

    public string Show() => _card.Show("") + " " + _card[3] + " " + _card.Count + " " + _pair.Sum() + " " + _pair.First.Show("f") + " " + _pair.Second.Show("s");
    public int Compare() => _card.Both(in _pair.First) + Open.Value;
}

static class Program
{
    static string Look(in Card card)
    {
        ref readonly Card same = ref card;
        return card.Show("in ") + card.HasNode + card[2] + card.Count + same.Value + (card.Node == null ? "" : $"{card.Node.Value}");
    }

    static Card Make(int value) => new Card(value, "c");

    static int Main()
    {
        var card = Make(4);
        card.Count = 7;
        card.Increase();
        card.Node!.Double();
        Console.WriteLine(Look(in card));
        Console.WriteLine(Make(5).Show("temporary ") + Make(6).Value + Make(7)[2]);
        Console.WriteLine(card.Both(in card));

        var table = new Table(card, new Pair(Make(1), Make(2)));
        Console.WriteLine(table.Show());
        Console.WriteLine($"{table.Open.HasNode} {table.Compare()}");
        table.Open = Make(9);
        Console.WriteLine($"{table.Open.Show("open ")} {table.Open.HasNode} {table.Open[2]} {table.Open.Count} {table.Compare()}");
        Console.WriteLine(LookOwn(default(Card).HasNode ? Make(1) : Make(2)));
        return 0;
    }

    static string LookOwn(Card card) => "own " + Look(in card);
}
