namespace Ledger.Accounts;

internal enum PayResult
{
    Paid,
    NoSuchAccount,
    InvalidAmount,
    NotEnough,
}

internal sealed class Account
{
    public const int Start = 10000;

    public Account(string name)
    {
        Name = name;
        Cents = Start;
    }

    public string Name { get; }

    public int Cents { get; set; }
}
