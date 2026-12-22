using System;

sealed class Node { public int Key; public Node? Next; }

static class Program
{
    static ref Node? Find(ref Node? slot, int key)
    {
        if (slot == null || slot.Key >= key)
        {
            return ref slot;
        }

        return ref Find(ref slot.Next, key);
    }

    static void Insert(ref Node? head, int key)
    {
        ref Node? slot = ref Find(ref head, key);
        var node = new Node();
        node.Key = key;
        node.Next = slot;
        slot = node;
    }

    static int Main()
    {
        Node? head = null;
        Insert(ref head, 5);
        Insert(ref head, 2);
        Insert(ref head, 9);
        Insert(ref head, 5);
        Insert(ref head, 1);
        int count = 0;
        ref readonly Node? walk = ref head;
        while (walk != null)
        {
            Console.Write(walk.Key);
            Console.Write(' ');
            count = count + 1;
            walk = ref walk.Next;
        }

        return count;
    }
}
