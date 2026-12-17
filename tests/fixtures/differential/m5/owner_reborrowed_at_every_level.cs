sealed class Account { public int Balance; public int Fee; }

static class Program
{
    static void Add(ref int target, int amount) { target += amount; }
    static void Deposit(ref Account account, int amount) { Add(ref account.Balance, amount); Charge(ref account); }
    static void Charge(ref Account account) { ref int fee = ref account.Fee; Add(ref fee, 1); fee++; account.Balance -= 2; }
    static int Read(in Account account) => account.Balance * 10 + account.Fee;
    static int Forward(in Account account) => Read(in account);
    static int Show(ref Account account) { Deposit(ref account, 5); return Forward(in account); }

    static int Main()
    {
        var account = new Account();
        Deposit(ref account, 10);
        ref Account alias = ref account;
        Deposit(ref alias, 1);
        return Show(ref alias);
    }
}
