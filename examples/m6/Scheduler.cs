using System;

namespace Scheduler;

// A simulation of machines that process jobs. The events that are still to come are in a list that is sorted by time.
// Nodes move between this list, the queues of waiting jobs and a pool of free nodes, and no node is ever copied.
internal static class Program
{
    private const int Machines = 3;
    private const int Jobs = 40;

    private static int Main()
    {
        var pool = new Pool();
        var events = new EventList();
        var waiting = new JobQueue();
        var random = new Random(2024);
        var isBusy = new bool[Machines];
        int arrived = 0;
        int finished = 0;
        int longestQueue = 0;
        long totalWait = 0;

        events.Add(pool.Create(new Event { Time = 0, Kind = EventKind.Arrival }));
        while (true)
        {
            var node = events.TakeFirst();
            if (node == null)
            {
                break;
            }

            var current = node.Value;
            pool.Return(node);
            if (current.Kind == EventKind.Arrival)
            {
                arrived++;
                waiting.Add(pool.Create(new Event { Time = current.Time, Job = arrived }));
                if (arrived < Jobs)
                {
                    events.Add(pool.Create(new Event { Time = current.Time + 1 + random.Next(6), Kind = EventKind.Arrival }));
                }
            }
            else
            {
                isBusy[current.Machine] = false;
                finished++;
                Console.WriteLine($"{current.Time}: machine {current.Machine} has finished job {current.Job}");
            }

            // Every free machine takes the next job.
            for (int i = 0; i < isBusy.Length; i++)
            {
                if (isBusy[i])
                {
                    continue;
                }

                var job = waiting.TakeFirst();
                if (job == null)
                {
                    break;
                }

                isBusy[i] = true;
                totalWait += current.Time - job.Value.Time;
                job.Value.Time = current.Time + 5 + random.Next(12);
                job.Value.Machine = i;
                job.Value.Kind = EventKind.Finished;
                events.Add(job);
            }

            if (waiting.Count > longestQueue)
            {
                longestQueue = waiting.Count;
            }
        }

        Console.WriteLine($"{finished} of {arrived} jobs, total wait {totalWait}, longest queue {longestQueue}");
        Console.WriteLine($"{pool.Created} nodes created, {pool.Reused} reused");
        return finished == Jobs ? 0 : 1;
    }
}

internal enum EventKind
{
    Arrival,
    Finished,
}

internal struct Event
{
    public long Time;
    public EventKind Kind;
    public int Job;
    public int Machine;
}

internal sealed class Node
{
    public Event Value;
    public Node? Next;

    public Node(Event value)
    {
        Value = value;
    }
}

// Keeps nodes that are not needed at the moment.
internal sealed class Pool
{
    private Node? _free;

    public int Created { get; private set; }

    public int Reused { get; private set; }

    public Node Create(Event value)
    {
        var node = _free;
        if (node == null)
        {
            Created++;
            return new Node(value);
        }

        _free = node.Next;
        node.Next = null;
        node.Value = value;
        Reused++;
        return node;
    }

    public void Return(Node node)
    {
        node.Next = _free;
        _free = node;
    }
}

// Sorted by time. Events at the same time stay in the order in which they were added.
internal sealed class EventList
{
    private Node? _first;

    public void Add(Node node)
    {
        ref Node? place = ref _first;
        while (place != null && place.Value.Time <= node.Value.Time)
        {
            place = ref place.Next;
        }

        node.Next = place;
        place = node;
    }

    public Node? TakeFirst()
    {
        var node = _first;
        if (node == null)
        {
            return null;
        }

        _first = node.Next;
        node.Next = null;
        return node;
    }
}

// First in, first out. Two lists: one that gives nodes away, and one that collects new ones in reverse order.
internal sealed class JobQueue
{
    private Node? _out;
    private Node? _in;

    public int Count { get; private set; }

    public void Add(Node node)
    {
        node.Next = _in;
        _in = node;
        Count++;
    }

    public Node? TakeFirst()
    {
        if (_out == null)
        {
            Turn();
        }

        var node = _out;
        if (node == null)
        {
            return null;
        }

        _out = node.Next;
        node.Next = null;
        Count--;
        return node;
    }

    private void Turn()
    {
        while (_in != null)
        {
            var node = _in;
            _in = node.Next;
            node.Next = _out;
            _out = node;
        }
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
