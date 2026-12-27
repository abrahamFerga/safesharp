using System;
using System.Collections.Generic;
using SafeSharp;

sealed class Job
{
    public readonly string Name;
    public int Priority;
    public Job(string name, int priority) { Name = name; Priority = priority; }
}

sealed class Jobs
{
    private readonly Queue<Job> _all = new Queue<Job>();
    public int Count => _all.Count;
    public void Add(Job job) { _all.Enqueue(job); }

    public Option<Job> TakeMostUrgent()
    {
        string? name = null;
        int priority = 0;
        foreach (var job in _all)
        {
            if (name == null || job.Priority > priority) { name = job.Name; priority = job.Priority; }
        }

        return name == null ? new None() : Take(name);
    }

    public Option<Job> Take(string name)
    {
        Option<Job> found = new None();
        for (int i = _all.Count; i > 0; i--)
        {
            Job job = _all.Dequeue();
            if (found.IsNone && job.Name == name) { found = new Some<Job>(job); }
            else { _all.Enqueue(job); }
        }

        return found;
    }
}

static class Program
{
    static void Main()
    {
        var jobs = new Jobs();
        jobs.Add(new Job("wash", 2));
        jobs.Add(new Job("cook", 5));
        jobs.Add(new Job("read", 1));
        Console.WriteLine(jobs.Take("sleep").IsNone);
        if (jobs.Take("read") is Some<Job> read)
        {
            read.Value.Priority = 9;
            Console.WriteLine($"{read.Value.Name} {read.Value.Priority} {jobs.Count}");
            jobs.Add(read.Value);
        }

        var next = jobs.TakeMostUrgent();
        while (next.IsSome)
        {
            Job job = next.Unwrap();
            Console.WriteLine($"{job.Name} {job.Priority}");
            next = jobs.TakeMostUrgent();
        }

        Console.WriteLine(jobs.Count);
    }
}
