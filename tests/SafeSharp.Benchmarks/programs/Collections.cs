using System.Collections.Generic;

// 20,000 accounts in a dictionary, each with a list of its entries: 200,000 entries are booked, half of the accounts are
// closed, and the rest is summed up.
sealed class Entry
{
    public readonly int Day;
    public readonly int Amount;

    public Entry(int day, int amount)
    {
        Day = day;
        Amount = amount;
    }
}

sealed class Account
{
    public readonly List<Entry> Entries = new List<Entry>();
    public long Balance;

    public void Book(int day, int amount)
    {
        Entries.Add(new Entry(day, amount));
        Balance += amount;
    }
}

static class Program
{
    const int Accounts = 20000;

    static int Main()
    {
        var accounts = new Dictionary<int, Account>();
        for (int i = 0; i < Accounts; i++)
        {
            accounts.Add(i * 7, new Account());
        }

        uint state = 1;
        for (int i = 0; i < Accounts * 10; i++)
        {
            state = state * 1664525 + 1013904223;
            int number = (int)(state >> 8) % Accounts * 7;
            accounts[number].Book(i / 1000, i % 100);
        }

        for (int i = 0; i < Accounts; i += 2)
        {
            accounts.Remove(i * 7);
        }

        long balance = 0;
        long entries = 0;
        for (int i = 0; i < Accounts; i++)
        {
            if (accounts.ContainsKey(i * 7))
            {
                balance += accounts[i * 7].Balance;
                foreach (var entry in accounts[i * 7].Entries)
                {
                    entries += entry.Amount + entry.Day % 2 - entry.Day % 2;
                }
            }
        }

        return accounts.Count == Accounts / 2 && balance == entries ? 42 : 1;
    }
}
