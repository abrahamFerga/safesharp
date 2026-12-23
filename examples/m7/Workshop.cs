using System;
using System.Collections.Generic;

namespace Workshop;

// Simulates a workshop for bicycles. Each line of the input is one event:
//   c <customer>             a customer registers
//   j <customer> <hours>     a customer brings a bicycle that needs this many hours of work
//   w <hours>                every mechanic works this long
//   u                        the job that was finished last comes back, because something is still wrong
//   p <customer>             a customer pays, takes the finished bicycles and leaves
// Every object has one owner. A job moves from the queue to a mechanic, to the finished jobs and to its customer.
internal static class Program
{
    private static int Main()
    {
        var shop = new Shop(2);
        while (Input.TryReadWord(out char command))
        {
            switch (command)
            {
                case 'c':
                    shop.Register(Input.ReadNumber());
                    break;
                case 'j':
                    shop.Bring(Input.ReadNumber(), Input.ReadNumber());
                    break;
                case 'w':
                    shop.Work(Input.ReadNumber());
                    break;
                case 'u':
                    shop.Reopen();
                    break;
                case 'p':
                    shop.Pay(Input.ReadNumber());
                    break;
                default:
                    Console.WriteLine($"unknown command '{command}'");
                    return 2;
            }
        }

        shop.Report();
        return shop.Open;
    }
}

internal sealed class Job
{
    public readonly int Number;
    public readonly int Customer;
    public int HoursLeft;
    public int HoursWorked;

    public Job(int number, int customer, int hours)
    {
        Number = number;
        Customer = customer;
        HoursLeft = hours;
    }
}

internal sealed class Customer
{
    // The bicycles that are ready.
    public List<Job> Ready = new();
    public int Visits;
}

// A place for at most one object of any type.
internal sealed class Place<T>
{
    private T? _content;

    public bool IsEmpty => _content == null;

    // Lends the object. It stays here.
    public T? Content => _content;

    public void Put(T content)
    {
        _content = content;
    }

    public T? Take()
    {
        T? content = _content;
        _content = default;
        return content;
    }
}

internal sealed class Shop
{
    private const int PricePerHour = 45;

    private readonly Dictionary<int, Customer> _customers = new();
    private readonly Queue<Job> _waiting = new();
    private readonly List<Place<Job>> _mechanics = new();
    private readonly Stack<Job> _finished = new();
    private int _jobs;
    private int _income;

    public Shop(int mechanics)
    {
        for (int i = 0; i < mechanics; i++)
        {
            _mechanics.Add(new Place<Job>());
        }
    }

    // The number of jobs that are not finished.
    public int Open
    {
        get
        {
            int open = _waiting.Count;
            foreach (var mechanic in _mechanics)
            {
                open += mechanic.IsEmpty ? 0 : 1;
            }

            return open;
        }
    }

    public void Register(int customer)
    {
        bool isNew = _customers.TryAdd(customer, new Customer());
        _customers[customer].Visits++;
        Console.WriteLine($"customer {customer} is {(isNew ? "new" : "back")}");
    }

    public void Bring(int customer, int hours)
    {
        if (!_customers.ContainsKey(customer))
        {
            Console.WriteLine($"nobody knows customer {customer}");
            return;
        }

        _jobs++;
        _waiting.Enqueue(new Job(_jobs, customer, hours));
        Console.WriteLine($"job {_jobs} waits behind {_waiting.Count - 1} others");
    }

    public void Work(int hours)
    {
        for (int hour = 0; hour < hours; hour++)
        {
            for (int i = 0; i < _mechanics.Count; i++)
            {
                if (_mechanics[i].IsEmpty && _waiting.TryDequeue(out var next))
                {
                    _mechanics[i].Put(next);
                }

                // The job stays with the mechanic, and changes there.
                var job = _mechanics[i].Content;
                if (job == null)
                {
                    continue;
                }

                job.HoursLeft--;
                job.HoursWorked++;
                if (job.HoursLeft <= 0)
                {
                    Console.WriteLine($"mechanic {i + 1} finishes job {job.Number}");
                    Finish(i);
                }
            }
        }
    }

    public void Reopen()
    {
        if (!_finished.TryPop(out var job))
        {
            Console.WriteLine("nothing is finished");
            return;
        }

        job.HoursLeft = 1;
        Console.WriteLine($"job {job.Number} comes back");
        _waiting.Enqueue(job);
    }

    public void Pay(int customer)
    {
        // The jobs of other customers stay in the same order.
        var others = new Stack<Job>();
        while (_finished.TryPop(out var job))
        {
            if (job.Customer == customer)
            {
                _customers[customer].Ready.Add(job);
            }
            else
            {
                others.Push(job);
            }
        }

        while (others.Count > 0)
        {
            _finished.Push(others.Pop());
        }

        if (!_customers.Remove(customer, out var leaving))
        {
            Console.WriteLine($"nobody knows customer {customer}");
            return;
        }

        int hours = 0;
        Console.Write($"customer {customer} takes");
        foreach (var job in leaving.Ready)
        {
            hours += job.HoursWorked;
            Console.Write($" {job.Number}");
        }

        _income += hours * PricePerHour;
        Console.WriteLine($" and pays {hours * PricePerHour} after {leaving.Visits} visits");
    }

    public void Report()
    {
        Console.Write("waiting:");
        foreach (var job in _waiting)
        {
            Console.Write($" {job.Number}({job.HoursLeft})");
        }

        Console.WriteLine();
        Console.Write("finished:");
        foreach (var job in _finished)
        {
            Console.Write($" {job.Number}");
        }

        Console.WriteLine();
        foreach (var (number, customer) in _customers)
        {
            Console.WriteLine($"customer {number}: {customer.Visits} visits");
        }

        Console.WriteLine($"income {_income}");
    }

    private void Finish(int mechanic)
    {
        var job = _mechanics[mechanic].Take();
        if (job != null)
        {
            _finished.Push(job);
        }
    }
}

internal static class Input
{
    // The first character after spaces and line ends.
    public static bool TryReadWord(out char first)
    {
        int c = Console.Read();
        while (c == ' ' || c == '\r' || c == '\n')
        {
            c = Console.Read();
        }

        first = c < 0 ? ' ' : (char)c;
        return c >= 0;
    }

    public static int ReadNumber()
    {
        int number = 0;
        if (TryReadWord(out char c))
        {
            int digit = c;
            while (digit >= '0' && digit <= '9')
            {
                number = number * 10 + (digit - '0');
                digit = Console.Read();
            }
        }

        return number;
    }
}
