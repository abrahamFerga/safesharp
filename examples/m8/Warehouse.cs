using System;

namespace Warehouse;

// Items lie on shelves, in lists that are sorted by number. The program finds items where they are and changes them
// there, moves them between shelves without copying them, and counts what it does through references into an array.
internal static class Program
{
    private const int Shelves = 3;

    private static int Main()
    {
        var store = new Store();
        var random = new Random(2026);
        for (int i = 0; i < 24; i++)
        {
            store.Receive(random.Next(Shelves), 100 + random.Next(40), 1 + random.Next(9));
        }

        store.Print();

        // Orders take from an item where it lies. An empty item leaves its shelf.
        for (int i = 0; i < 30; i++)
        {
            int number = 100 + random.Next(40);
            int wanted = 1 + random.Next(6);
            int taken = store.Take(number, wanted);
            if (taken > 0)
            {
                Console.WriteLine($"order for {wanted} of {number}: {taken}");
            }
        }

        // The first shelf is cleared into the second, and the third into the first.
        store.MoveAll(0, 1);
        store.MoveAll(2, 0);

        store.Print();
        Console.WriteLine($"received {store.Count(Activity.Received)}, sold {store.Count(Activity.Sold)}, emptied {store.Count(Activity.Emptied)}, moved {store.Count(Activity.Moved)}");
        return store.Check();
    }
}

internal enum Activity
{
    Received,
    Sold,
    Emptied,
    Moved,
}

internal sealed class Item
{
    public int Number;
    public int Quantity;
    public Item? Next;

    public Item(int number, int quantity)
    {
        Number = number;
        Quantity = quantity;
    }

    // Lends the last item of the list that starts here.
    public Item Last()
    {
        if (Next == null)
        {
            return this;
        }

        return Next.Last();
    }
}

internal sealed class Shelf
{
    public Item? First;

    // Lends the first item, or null.
    public Item? Front() => First;

    // Lends the item with this number, or null. The item stays on the shelf.
    public Item? this[int number]
    {
        get
        {
            ref Item? item = ref First;
            while (item != null && item.Number < number)
            {
                item = ref item.Next;
            }

            if (item == null || item.Number != number)
            {
                return null;
            }

            return item;
        }
    }

    // Gives the item with this number away, or returns null.
    public Item? Remove(int number)
    {
        ref Item? item = ref First;
        while (item != null && item.Number < number)
        {
            item = ref item.Next;
        }

        if (item == null || item.Number != number)
        {
            return null;
        }

        var removed = item;
        item = removed.Next;
        removed.Next = null;
        return removed;
    }

    // Keeps the order by number. An item with a number that is already there joins it.
    public void Add(Item added)
    {
        var existing = this[added.Number];
        if (existing != null)
        {
            existing.Quantity += added.Quantity;
            return;
        }

        ref Item? place = ref First;
        while (place != null && place.Number < added.Number)
        {
            place = ref place.Next;
        }

        added.Next = place;
        place = added;
    }

    public int Total()
    {
        int total = 0;
        var item = Front();
        while (item != null)
        {
            total += item.Quantity;
            item = item.Next;
        }

        return total;
    }

    public void Print(int index)
    {
        Console.Write($"shelf {index}:");
        var item = Front();
        while (item != null)
        {
            Console.Write($" {item.Number}x{item.Quantity}");
            item = item.Next;
        }

        var front = Front();
        if (front != null)
        {
            Console.Write($" (last {front.Last().Number})");
        }

        Console.WriteLine();
    }
}

internal sealed class Store
{
    public int[] Counts;
    public Shelf First;
    public Shelf Second;
    public Shelf Third;

    public Store()
    {
        Counts = new int[4];
        First = new Shelf();
        Second = new Shelf();
        Third = new Shelf();
    }

    // A reference to the counter, so that callers can change it in place.
    public ref int Counter(Activity activity) => ref Counts[(int)activity];

    public int Count(Activity activity) => Counter(activity);

    // Lends one of the shelves.
    public Shelf At(int index)
    {
        if (index == 0)
        {
            return First;
        }

        if (index == 1)
        {
            return Second;
        }

        return Third;
    }

    public void Receive(int shelf, int number, int quantity)
    {
        At(shelf).Add(new Item(number, quantity));
        Counter(Activity.Received) += quantity;
    }

    // Takes from the first shelf that has the item, as much as there is.
    public int Take(int number, int wanted)
    {
        for (int shelf = 0; shelf < 3; shelf++)
        {
            var item = At(shelf)[number];
            if (item == null)
            {
                continue;
            }

            // The item is not used after this, so the store can change its counters.
            int taken = Math.Min(wanted, item.Quantity);
            item.Quantity -= taken;
            bool isEmpty = item.Quantity == 0;
            Counter(Activity.Sold) += taken;
            if (isEmpty)
            {
                At(shelf).Remove(number);
                Counter(Activity.Emptied)++;
            }

            return taken;
        }

        return 0;
    }

    public void MoveAll(int from, int to)
    {
        while (true)
        {
            var front = At(from).Front();
            if (front == null)
            {
                return;
            }

            int number = front.Number;
            var item = At(from).Remove(number);
            if (item == null)
            {
                return;
            }

            At(to).Add(item);
            Counter(Activity.Moved)++;
        }
    }

    public void Print()
    {
        for (int shelf = 0; shelf < 3; shelf++)
        {
            At(shelf).Print(shelf);
        }
    }

    // The received quantity is what is left and what was sold.
    public int Check()
    {
        int left = 0;
        for (int shelf = 0; shelf < 3; shelf++)
        {
            left += At(shelf).Total();
        }

        return left + Count(Activity.Sold) == Count(Activity.Received) ? 0 : 1;
    }
}

// The same numbers on every target.
internal struct Random
{
    private uint _state;

    public Random(uint seed)
    {
        _state = seed;
    }

    public int Next(int limit)
    {
        _state = _state * 1664525 + 1013904223;
        return (int)((_state >> 16) % (uint)limit);
    }
}
