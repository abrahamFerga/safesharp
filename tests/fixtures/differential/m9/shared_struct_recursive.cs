using System;
using System.Collections.Generic;
using SafeSharp;

// A struct that has a share of something with the same struct, as 'struct S { x: Option<Rc<S>> }' in Rust.
struct Direct
{
    public Shared<Direct>? Next;
    public int Number;
}

struct InList
{
    public Shared<List<InList>>? Children;
    public int Number;
}

struct InArray
{
    public Shared<InArray[]>? Children;
    public int Number;
}

struct InDictionary
{
    public Shared<Dictionary<string, InDictionary>>? Children;
    public int Number;
}

struct InLock
{
    public Shared<Locked<InLock>>? Next;
    public int Number;
}

struct InChannel
{
    public Shared<Channel<InChannel>>? Next;
    public int Number;
}

struct Twice
{
    public Shared<Shared<Twice>>? Next;
    public int Number;
}

struct Outer
{
    public Inner Inner;
    public int Number;
}

struct Inner
{
    public Shared<Outer>? Next;
}

record struct Pair(int Number, (Shared<Pair>? Left, Shared<Pair>? Right) Both);

struct Put : IChange<InLock>
{
    public InLock Value;

    public void Change(ref InLock content)
    {
        content = Value;
    }
}

struct Sum : IChange<InLock>
{
    public int Total;
    public InLock Next;

    public void Change(ref InLock content)
    {
        Total += content.Number;
        Next = content;
    }
}

static class Program
{
    const int Length = 1000;

    static int Count(in InList tree)
    {
        int count = 1;
        if (tree.Children != null)
        {
            foreach (var child in tree.Children.Value)
            {
                count += Count(in child);
            }
        }

        return count;
    }

    static int SumOf(Pair pair) => pair.Number
        + (pair.Both.Left == null ? 0 : SumOf(pair.Both.Left.Value))
        + (pair.Both.Right == null ? 0 : SumOf(pair.Both.Right.Value));

    static int Main()
    {
        var direct = new Direct();
        var array = new InArray();
        var dictionary = new InDictionary();
        var twice = new Twice();
        var outer = new Outer();
        var locked = new InLock();
        for (int i = 1; i <= Length; i++)
        {
            direct = new Direct { Next = new Shared<Direct>(direct), Number = i };
            array = new InArray { Children = new Shared<InArray[]>(new InArray[] { array, default }), Number = i };
            if (i % 5 == 0)
            {
                dictionary = new InDictionary { Children = new Shared<Dictionary<string, InDictionary>>(new Dictionary<string, InDictionary> { { "a", dictionary }, { "b", default } }), Number = i };
            }

            twice = new Twice { Next = new Shared<Shared<Twice>>(new Shared<Twice>(twice)), Number = i };
            outer = new Outer { Inner = new Inner { Next = new Shared<Outer>(outer) }, Number = i };
            locked = new InLock { Next = new Shared<Locked<InLock>>(new Locked<InLock>(locked)), Number = i };
        }

        long sum = 0;
        while (direct.Next != null)
        {
            sum += direct.Number;
            direct = direct.Next.Value;
        }

        Console.WriteLine($"{sum} {array.Children!.Value[0].Number} {dictionary.Children!.Value["a"].Number} {twice.Next!.Value.Value.Number} {outer.Inner.Next!.Value.Number}");
        var add = new Sum();
        for (var next = locked; next.Next != null; next = add.Next)
        {
            next.Next.Value.Change(ref add);
        }

        Console.WriteLine(add.Total);

        var tree = new InList();
        for (int i = 0; i < 6; i++)
        {
            tree = new InList { Children = new Shared<List<InList>>(new List<InList> { tree, tree, new InList() }), Number = i };
        }

        Console.WriteLine(Count(in tree));
        var channel = new Shared<Channel<InChannel>>(new Channel<InChannel>(4));
        channel.Value.Send(new InChannel { Next = new Shared<Channel<InChannel>>(new Channel<InChannel>(1)), Number = 7 });
        channel.Value.Send(new InChannel { Number = 8 });
        while (channel.Value.Receive(out var item))
        {
            Console.WriteLine($"{item.Number} {item.Next != null}");
            if (item.Next == null)
            {
                break;
            }

            item.Next.Value.Send(new InChannel { Number = 1 });
        }

        var pair = new Pair(1, (null, null));
        for (int i = 2; i < 8; i++)
        {
            var share = new Shared<Pair>(pair);
            pair = new Pair(i, (share, i % 2 == 0 ? share : null));
        }

        Console.WriteLine(SumOf(pair));
        var changed = pair with { Number = 0 };
        Console.WriteLine(changed.Both.Left == pair.Both.Left);

        // A circle needs a lock. It is taken apart before the end.
        var circle = new Shared<Locked<InLock>>(new Locked<InLock>(default));
        var put = new Put { Value = new InLock { Next = circle, Number = 5 } };
        circle.Value.Change(ref put);
        put.Value = default;
        circle.Value.Change(ref put);
        return 0;
    }
}
