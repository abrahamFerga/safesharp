using System;
using System.Collections.Generic;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Register<T>
{
    public Item Label = new Item(100);
    public Dictionary<int, T> Items = new Dictionary<int, T>();

    public int Keys()
    {
        int sum = 0;
        foreach (var (key, value) in Items) { sum += key; }
        return sum;
    }
}

sealed class Stock
{
    public Item Label = new Item(200);
    public Dictionary<int, Item> Items = new Dictionary<int, Item>();

    public int Sum()
    {
        int sum = 0;
        foreach (var (key, value) in Items) { sum += key * value.Value; }
        return sum;
    }

    public void Raise()
    {
        foreach (var (key, value) in Items) { value.Value += key; }
    }

    public Item From(int first)
    {
        foreach (var (key, value) in Items)
        {
            if (key >= first) { return value; }
        }
        return Label;
    }

    public Item this[int first]
    {
        get
        {
            foreach (var (key, value) in Items)
            {
                if (key >= first) { return value; }
            }
            return Label;
        }
    }
}

static class Program
{
    static int Read(in Stock stock) => stock.Sum();
    static int Read<T>(in Register<T> register) => register.Keys();
    static int Lent(in Stock stock) => stock.From(3).Value * 1000 + stock[9].Value;
    static int Add(in Item label, int value) => label.Value + value;

    static int Main()
    {
        var stock = new Stock();
        stock.Items[2] = new Item(3);
        stock.Items[4] = new Item(5);
        var register = new Register<Item>();
        register.Items[6] = new Item(1);
        register.Items[7] = new Item(1);

        // A method that only reads can be called through 'in', and while another part of the object is lent.
        Console.WriteLine($"{Read(in stock)} {Read(in register)}");
        Console.WriteLine($"{Add(in stock.Label, stock.Sum())} {Add(in register.Label, register.Keys())}");
        stock.Raise();

        // A method and an indexer with such a loop lend an element: shared through 'in', and to change it otherwise.
        Console.WriteLine(Lent(in stock));
        stock.From(3).Value += 10;
        stock[1].Value++;
        stock[5].Value--;
        Console.WriteLine(Lent(in stock));
        return Read(in stock);
    }
}
