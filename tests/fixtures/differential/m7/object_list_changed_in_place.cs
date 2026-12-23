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
    private List<Item> _items = new List<Item>();

    public int Total => Sum(in _items);

    public Item this[int index] => _items[index];

    public void Add(Item item) => _items.Add(item);

    public Item Largest()
    {
        int best = 0;
        for (int i = 1; i < _items.Count; i++)
        {
            if (_items[i].Value > _items[best].Value)
            {
                best = i;
            }
        }

        return _items[best];
    }

    public void Double()
    {
        foreach (var item in _items)
        {
            item.Value *= 2;
        }
    }

    private static int Sum(in List<Item> items)
    {
        int sum = 0;
        foreach (var item in items)
        {
            sum += item.Value;
        }

        return sum;
    }
}

static class Program
{
    static void Increase(ref int value) => value += 1000;

    static int Read(in Item item) => item.Value;

    static int Main()
    {
        var list = new List<Item> { new Item(1), new Item(2) };
        list[0].Value++;
        list[0].Value += 5;
        int other = list[0].Value;
        list[1].Value = other;
        Increase(ref list[1].Value);
        var second = list[1];
        second.Value++;
        Console.WriteLine(Read(in second));
        Console.WriteLine(list[0].Value + list[1].Value);

        var team = new Team();
        team.Add(new Item(3));
        team.Add(new Item(5));
        team.Add(new Item(4));
        team.Largest().Value = 1;
        team.Double();
        team[2].Value++;
        Console.WriteLine(team.Total);
        Console.WriteLine(team.Largest().Id);
        return team[1].Value;
    }
}
