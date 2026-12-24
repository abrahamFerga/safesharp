using System.Collections.Generic;
using System.Text;

namespace Ledger.Accounts;

internal sealed class Book
{
    private readonly List<Account> _accounts = new List<Account>();

    public void Open(string name)
    {
        if (name != "" && IndexOf(name) < 0)
        {
            _accounts.Add(new Account(name));
        }
    }

    public PayResult Pay(string from, string to, int cents)
    {
        int source = IndexOf(from);
        int target = IndexOf(to);
        if (source < 0 || target < 0)
        {
            return PayResult.NoSuchAccount;
        }

        if (cents == 0)
        {
            return PayResult.InvalidAmount;
        }

        if (_accounts[source].Cents < cents)
        {
            return PayResult.NotEnough;
        }

        _accounts[source].Cents -= cents;
        _accounts[target].Cents += cents;
        return PayResult.Paid;
    }

    public string Describe()
    {
        var text = new StringBuilder();
        foreach (var account in _accounts)
        {
            int cents = account.Cents % 100;
            text.AppendLine($"{account.Name}: {account.Cents / 100}.{(cents < 10 ? "0" : "")}{cents}");
        }

        return text.ToString();
    }

    private int IndexOf(string name)
    {
        for (int i = 0; i < _accounts.Count; i++)
        {
            if (_accounts[i].Name == name)
            {
                return i;
            }
        }

        return -1;
    }
}
