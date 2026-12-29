using System;

sealed class Ticket : IDisposable, IEquatable<Ticket>
{
    public int Number;

    public bool Equals(Ticket? other) => other != null && Number == other.Number;

    public void Dispose() => Number = 0;
}

static class Program
{
    static void Main()
    {
        using var ticket = new Ticket();
        Console.WriteLine(ticket.Equals(new Ticket()));
    }
}
