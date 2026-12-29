using System;
using System.Collections.Generic;

sealed class Level : IComparable<Level>
{
    public int Value;
    public Level(int value) { Value = value; }
    public int CompareTo(Level? other) => other == null ? 1 : Value.CompareTo(other.Value);
}

sealed class Job
{
    public string Name;
    public Job(string name) { Name = name; }
}

static class Program
{
    static void Main()
    {
        var jobs = new PriorityQueue<Job, Level>();
        jobs.Enqueue(new Job("late"), new Level(3));
        jobs.Enqueue(new Job("soon"), new Level(1));
        while (jobs.TryDequeue(out var job, out var level))
        {
            Console.WriteLine($"{job.Name} {level.Value}");
        }

        var numbers = new PriorityQueue<int, Level>();
        numbers.Enqueue(7, new Level(2));
        if (numbers.TryDequeue(out int number, out var only))
        {
            Console.WriteLine($"{number} {only.Value}");
        }

        var some = new PriorityQueue<Job?, Level>();
        some.Enqueue(null, new Level(5));
        if (some.TryDequeue(out var missing, out var last) && missing == null)
        {
            Console.WriteLine($"null {last.Value}");
        }

        var texts = new PriorityQueue<string, string>();
        texts.Enqueue("b", "2");
        texts.Enqueue("a", "1");
        if (texts.TryDequeue(out var text, out var key))
        {
            Console.WriteLine($"{text.Length} {key.Length} {text}{key}");
        }

        if (texts.TryPeek(out var next, out var nextKey))
        {
            Console.WriteLine($"{next.Length} {nextKey.Length} {next}{nextKey}");
        }

        jobs.Enqueue(new Job("x"), new Level(9));
        if (jobs.TryDequeue(out _, out var other))
        {
            Console.WriteLine(other.Value);
        }
    }
}
