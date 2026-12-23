using System;
using System.Collections.Generic;

sealed class Item
{
    public int Id { get; }
    public int Value;

    public Item(int id)
    {
        Id = id;
        Value = id * 10;
    }
}

sealed class Team
{
    private List<List<Item>> _groups = new List<List<Item>>();

    public void Add(List<Item> group)
    {
        _groups.Add(group);
    }

    public void Raise(int amount)
    {
        foreach (var group in _groups)
        {
            foreach (var item in group)
            {
                item.Value += amount;
            }
        }
    }

    public int Sum()
    {
        int sum = 0;
        foreach (var group in _groups)
        {
            foreach (var item in group)
            {
                sum += item.Value;
            }
        }

        return sum;
    }
}

static class Program
{
    static int Sum(in List<List<Item>> groups)
    {
        int sum = 0;
        foreach (var group in groups)
        {
            foreach (var item in group)
            {
                sum += item.Value;
            }
        }

        return sum;
    }

    static int Main()
    {
        var team = new Team();
        team.Add(new List<Item> { new Item(1), new Item(2) });
        team.Add(new List<Item> { new Item(3) });
        team.Raise(5);
        Console.WriteLine(team.Sum());

        var groups = new List<List<Item>> { new List<Item> { new Item(1) }, new List<Item> { new Item(2) } };
        var first = groups[0];
        foreach (var item in first)
        {
            item.Value = 100;
        }

        Console.WriteLine(Sum(in groups));
        foreach (var group in groups)
        {
            var last = group[group.Count - 1];
            last.Value++;
        }

        Console.WriteLine(Sum(in groups));
        var rows = new Item?[]?[2];
        rows[0] = new Item?[] { new Item(4), null };
        foreach (var row in rows)
        {
            if (row != null)
            {
                foreach (var item in row)
                {
                    if (item != null)
                    {
                        item.Value -= 7;
                    }
                }
            }
        }

        return rows[0]![0]!.Value;
    }
}
