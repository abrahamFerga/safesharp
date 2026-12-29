using System;
using System.Diagnostics.Contracts;

interface ICard
{
    [Pure]
    int CompareTo(Card? other);
}

sealed class Card : ICard, IComparable<Card>
{
    public int Value;

    public int CompareTo(Card? other) => other == null ? 1 : Value - other.Value;
}

static class Program
{
    static void Main()
    {
        ICard card = new Card { Value = 5 };
        Console.WriteLine(card.CompareTo(null));
    }
}
