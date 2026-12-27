using System;

// Each step takes the job out of the state and puts another state in its place, also behind a reference and in the union itself.
sealed class Job
{
    public int Size;
    public Job? Next;
    public Job(int size, Job? next) { Size = size; Next = next; }
}

struct Waiting { public Job? Job; public Waiting(Job? job) { Job = job; } }

struct Running
{
    public Job? Job;
    public int Steps;
    public Running(Job? job, int steps) { Job = job; Steps = steps; }
}

struct Done { public int Total; public Done(int total) { Total = total; } }

union State(Waiting, Running, Done)
{
    // The same as Worker.Step, but for the union itself.
    public bool Step()
    {
        if (this is Waiting waiting)
        {
            this = new Running(waiting.Job, 100);
            return true;
        }

        if (this is Running running)
        {
            if (running.Job == null) { this = new Done(running.Steps); }
            else { this = new Running(running.Job.Next, running.Steps + running.Job.Size); }
            return true;
        }

        return false;
    }

    public readonly int Total() => this switch { Done d => d.Total, Running r => -r.Steps, Waiting => -1 };
}

sealed class Worker
{
    private State _state;
    public Worker(Job? job) { _state = new Waiting(job); }

    public bool Step()
    {
        if (_state is Waiting waiting)
        {
            _state = new Running(waiting.Job, 0);
            return true;
        }

        if (_state is Running running)
        {
            if (running.Job == null)
            {
                _state = new Done(running.Steps);
                return true;
            }

            int steps = running.Steps * 10 + running.Job.Size;
            Job? rest = running.Job.Next;
            running.Job = null;
            _state = new Running(rest, steps);
            return true;
        }

        return false;
    }

    // Looks only, so that nothing has to be put back.
    public Job? Current()
    {
        if (_state is Waiting waiting) { return waiting.Job; }
        switch (_state)
        {
            case Running running: return running.Job;
            default: return null;
        }
    }

    // Takes the job, and leaves the worker without one.
    public Job? Cancel()
    {
        if (_state is Waiting waiting)
        {
            _state = new Done(-1);
            return waiting.Job;
        }

        if (_state is Running running)
        {
            _state = new Done(-running.Steps);
            return running.Job;
        }

        return null;
    }

    public int Total() => _state.Total();
}

static class Program
{
    static Job? Jobs(int count)
    {
        Job? jobs = null;
        for (int i = count; i > 0; i--) { jobs = new Job(i, jobs); }
        return jobs;
    }

    static void Advance(ref State state, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            switch (state)
            {
                case Waiting waiting:
                    state = new Running(waiting.Job, 1000);
                    break;
                case Running running:
                    state = new Done(running.Steps);
                    break;
            }
        }
    }

    static void Main()
    {
        var worker = new Worker(Jobs(3));
        do
        {
            Console.WriteLine($"{worker.Total()} {(worker.Current() == null ? 0 : worker.Current()!.Size)}");
        }
        while (worker.Step());

        worker = new Worker(Jobs(4));
        worker.Step();
        worker.Step();
        worker.Current()!.Size = 50;
        Job? job = worker.Cancel();
        Console.WriteLine($"{job!.Size} {job.Next!.Size} {worker.Total()} {worker.Cancel() == null}");

        State state = new Waiting(Jobs(4));
        while (state.Step()) { Console.WriteLine(state.Total()); }
        state = new Waiting(Jobs(1));
        for (int i = 0; i < 3; i++)
        {
            Console.WriteLine(state.Total());
            Advance(ref state, 1);
        }

        Console.WriteLine(state.Total());
    }
}
