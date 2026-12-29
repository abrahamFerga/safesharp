using System;
using SafeSharp;

/// <summary>A channel is a queue with an end, also for one thread.</summary>
static class Program
{
    static int Main()
    {
        var numbers = new Channel<int>(3);
        Console.WriteLine(numbers.Send(1));
        Console.WriteLine(numbers.Send(2));
        Console.WriteLine(numbers.Receive(out int first));
        Console.WriteLine(first);
        numbers.Send(3);
        numbers.Send(4);
        numbers.Complete();
        numbers.Complete();
        Console.WriteLine(numbers.Send(5));
        while (numbers.Receive(out int number))
        {
            Console.WriteLine(number);
        }

        Console.WriteLine(numbers.Receive(out int none));
        Console.WriteLine(none);

        // Objects and strings move through it, and what nobody receives is freed with it.
        var items = new Channel<Item>(2);
        items.Send(new Item("a"));
        items.Send(new Item("b"));
        if (items.Receive(out var item))
        {
            item.Text += "!";
            Console.WriteLine(item.Text);
        }

        items.Complete();
        Console.WriteLine(items.Send(new Item("refused")));

        var texts = new Channel<string>(1);
        string text = "text";
        texts.Send(text + 1);
        if (texts.Receive(out var received))
        {
            Console.WriteLine(received);
        }

        texts.Complete();
        Console.WriteLine(texts.Receive(out var missing) ? missing : "nothing");

        var maybe = new Channel<Item?>(2);
        maybe.Send(null);
        maybe.Send(new Item("c"));
        Console.WriteLine(maybe.Receive(out var empty) && empty == null);
        Console.WriteLine(maybe.Receive(out var full) && full != null);

        var shared = new Shared<Item>(new Item("both"));
        var shares = new Channel<Shared<Item>>(1);
        shares.Send(shared);
        if (shares.Receive(out var same))
        {
            Console.WriteLine(same == shared);
        }

        return 0;
    }
}

sealed class Item
{
    public string Text;

    public Item(string text)
    {
        Text = text;
    }
}
