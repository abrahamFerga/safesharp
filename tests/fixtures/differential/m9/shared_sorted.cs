using System;
using System.Collections.Generic;
using SafeSharp;

// Shares as the elements of a priority queue and as the values of a sorted dictionary, in chains that go through these collections.
struct Link
{
    public Shared<Node>? To;
}

sealed class Node
{
    public string Name = "";
    public SortedDictionary<int, Link> Sorted = new SortedDictionary<int, Link>();
    public PriorityQueue<Shared<Node>, int> Next = new PriorityQueue<Shared<Node>, int>();
}

static class Program
{
    const int Length = 600;

    static int Main()
    {
        var queue = new PriorityQueue<Shared<string>, int>();
        var words = new SortedDictionary<string, Shared<string>>();
        foreach (string word in new[] { "delta", "alpha", "echo", "bravo", "charlie" })
        {
            var share = new Shared<string>(word);
            queue.Enqueue(share, word.Length);
            words[word] = share;
            words[word + "!"] = share;
        }

        Console.WriteLine(queue.Peek().Value);
        if (queue.TryPeek(out var peeked, out int priority))
        {
            Console.WriteLine($"{peeked.Value} {priority} {words[peeked.Value] == peeked}");
        }

        while (queue.Count > 1)
        {
            Console.Write($"{queue.Dequeue().Value} ");
        }

        var last = queue.EnqueueDequeue(words["echo"], 9);
        Console.WriteLine($"{last.Value} {words.TryGetValue("echo!", out var echo)} {echo == queue.Peek()}");
        words.Remove("echo");
        foreach (var (word, share) in words)
        {
            Console.Write($"{word}={share.Value} ");
        }

        Console.WriteLine();
        var node = new Shared<Node>(new Node { Name = "end" });
        for (int i = 0; i < Length; i++)
        {
            var next = new Node { Name = $"node {i}" };
            if (i % 2 == 0)
            {
                next.Sorted[i] = new Link { To = node };
                next.Sorted[-i] = new Link { To = node };
            }
            else
            {
                next.Next.Enqueue(node, i);
                next.Next.Enqueue(node, 0);
            }

            node = new Shared<Node>(next);
        }

        Console.WriteLine(node.Value.Name);
        var before = node.Value.Next.Peek();
        node = before;
        Console.WriteLine(node.Value.Name);
        if (before.Value.Sorted.TryGetValue(Length - 2, out var link) && link.To != null)
        {
            Console.WriteLine(link.To.Value.Name);
        }

        return 0;
    }
}
