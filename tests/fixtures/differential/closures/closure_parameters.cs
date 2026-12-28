using System;
using System.Collections.Generic;

delegate T Maker<T>(int n);

delegate void Exchange(ref string text, in int number, out int length);

delegate int Key(in Item item);

sealed class Item
{
    public int Price;

    public Item(int price)
    {
        Price = price;
    }

    public int Raise(int by)
    {
        Price += by;
        return Price;
    }

    public int Total(int count) => Price * count;
}

sealed class Tree
{
    private Tree? _left;
    private Tree? _right;
    private int _value;

    public Tree(int value)
    {
        _value = value;
    }

    public void Add(int value)
    {
        if (value < _value)
        {
            if (_left == null)
            {
                _left = new Tree(value);
            }
            else
            {
                _left.Add(value);
            }
        }
        else if (_right == null)
        {
            _right = new Tree(value);
        }
        else
        {
            _right.Add(value);
        }
    }

    public void Visit(Action<int> action)
    {
        if (_left != null)
        {
            _left.Visit(action);
        }

        action(_value);
        if (_right != null)
        {
            _right.Visit(action);
        }
    }

    public int SumUpTo(int limit)
    {
        int sum = 0;
        Visit(v =>
        {
            if (v > limit)
            {
                return;
            }

            sum += v + _value;
        });
        return sum;
    }
}

sealed class Holder<T>
{
    private List<T> _items = new List<T>();

    public void Add(T item) => _items.Add(item);

    public void Reverse(Comparison<T> comparison) => _items.Sort((a, b) => comparison(b, a));

    public int CountWhere(Predicate<T> match)
    {
        int count = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            if (match(_items[i]))
            {
                count++;
            }
        }

        return count;
    }

    public void Each<U>(Func<int, U> make, Action<U> use)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            use(make(i));
        }
    }
}

static class Program
{
    static int Triple(int x) => x * 3;

    static int Call(Func<int, int> f, int value) => f(value);

    static int CallTwice(Func<int, int> f, int value) => Call(f, f(value));

    static T Make<T>(Maker<T> maker, int n) => maker(n);

    static R Map<A, R>(A value, Func<A, R> map) => map(value);

    static int Rate(Key key, in Item item) => key(in item);

    static int Sum(Func<int, int> f, int n) => n == 0 ? 0 : f(n) + Sum(f, n - 1);

    static void Each(Action<int> action, int[] numbers)
    {
        foreach (int number in numbers)
        {
            action(number);
        }
    }

    static void Main()
    {
        Func<int, int> named = Triple;
        Console.WriteLine(named(2));
        Console.WriteLine(named.Invoke(3));
        Console.WriteLine(Call(Triple, 4));
        Console.WriteLine(CallTwice(x => x + 1, 5));
        Console.WriteLine(CallTwice(static x => x * x, 3));
        int offset = 10;
        Func<int, int> move = x => x + offset;
        Func<int, int> same = move;
        Console.WriteLine(CallTwice(same, move(1)));
        Console.WriteLine(Sum(x => x * offset, 4));

        // Methods of an object that change it and that only read it.
        var item = new Item(7);
        Func<int, int> raise = item.Raise;
        raise(1);
        Console.WriteLine(CallTwice(raise, 1));
        Console.WriteLine(Call(item.Total, 2));
        Console.WriteLine(Rate((in Item i) => i.Price - 1, in item));

        // Generic, with objects and strings.
        Console.WriteLine(Make(n => new Item(n), 12).Price);
        Console.WriteLine(Make(n => $"<{n}>", 13));
        Console.WriteLine(Map(new Item(14), i => i.Price + 1));
        Console.WriteLine(Map("ab", s => s + s));
        Exchange exchange = (ref string text, in int number, out int length) =>
        {
            length = text.Length;
            text = $"{text}{number}";
        };
        string word = "abc";
        int five = 5;
        exchange(ref word, in five, out int before);
        Console.WriteLine($"{word} {before}");

        // Early returns, recursion with the same delegate, and 'params'.
        var tree = new Tree(5);
        tree.Add(3);
        tree.Add(8);
        tree.Add(1);
        tree.Add(9);
        string line = "";
        tree.Visit(v => line += $"{v} ");
        Console.WriteLine(line);
        Console.WriteLine(tree.SumUpTo(8));
        int last = 0;
        Each(x => { last = last * 10 + x; Console.WriteLine(last); }, new int[] { 1, 2, 3 });
        Each(Print, new int[] { 7 });
        var holder = new Holder<string>();
        holder.Add("b");
        holder.Add("a");
        holder.Add("c");
        holder.Reverse((x, y) => (int)x[0] - (int)y[0]);
        Console.WriteLine(holder.CountWhere(s => s == "a"));
        holder.Each(i => i * 2, i => last += i);
        Console.WriteLine(last);
    }

    static void Print(int x) => Console.WriteLine(x);
}
