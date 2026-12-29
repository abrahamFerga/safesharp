struct Money
{
    public int Cents;

    public static Money operator +(Money a, Money b)
    {
        System.Console.WriteLine("add");
        return new Money { Cents = a.Cents + b.Cents };
    }
}

static class Program
{
    static readonly Money One = new Money { Cents = 100 };
    static readonly Money Two = One + One;

    static int Main() => Two.Cents - Two.Cents;
}
