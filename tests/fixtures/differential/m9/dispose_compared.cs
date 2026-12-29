using System;

sealed class Ticket : IDisposable, IComparable<Ticket>, IEquatable<Ticket>
{
    private readonly int _number;

    public Ticket(int number)
    {
        _number = number;
        Console.WriteLine($"open {number}");
    }

    public int CompareTo(Ticket? other) => other == null ? 1 : _number.CompareTo(other._number);

    public bool Equals(Ticket? other) => other != null && _number == other._number;

    public bool IsAfter(in Ticket other) => CompareTo(other) > 0 && !other.Equals(this);

    public override int GetHashCode() => _number;

    public void Dispose() => Console.WriteLine($"close {_number}");
}

static class Program
{
    static Ticket Next(int number) => new Ticket(number);

    static bool AreSame(in Ticket a, in Ticket b) => a.Equals(b);

    static void Main()
    {
        using var first = Next(1);
        using (var second = Next(2))
        {
            Console.WriteLine($"{first.Equals(second)} {first.CompareTo(second)} {second.CompareTo(first)}");
            Console.WriteLine($"{AreSame(in first, in first)} {AreSame(in first, in second)} {second.IsAfter(in first)}");
        }

        using var third = Next(1);
        Console.WriteLine($"{third.Equals(first)} {third.GetHashCode()}");
    }
}
