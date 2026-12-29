using System;
using System.Collections.Generic;
using SafeSharp;

/// <summary>Jobs with and without objects, several at once, inside each other, from a method, and closed on every way out.</summary>
static class Program
{
    static int Main()
    {
        var log = new Shared<Locked<List<string>>>(new Locked<List<string>>(new List<string>()));
        using (var first = Threads.Start(new Say(log, "first", null)))
        {
        }

        using (var second = Threads.Start(new Say(log, "second", new Note { Text = "with a note" })))
        {
        }

        using (var third = StartLater(log))
        {
            Console.WriteLine("started");
        }

        for (int i = 0; i < 5; i++)
        {
            using var each = Threads.Start(new Count { Log = log, Number = i });
            if (i == 1)
            {
                continue;
            }

            if (i == 3)
            {
                break;
            }
        }

        Console.WriteLine(Early(log, true));
        using (var outer = Threads.Start(new Outer(log)))
        {
        }

        var show = new Show();
        log.Value.Change(ref show);
        Console.WriteLine(Total());
        return 0;
    }

    static Worker StartLater(Shared<Locked<List<string>>> log)
    {
        return Threads.Start(new Say(log, "third", null));
    }

    static int Early(Shared<Locked<List<string>>> log, bool isEarly)
    {
        using var worker = Threads.Start(new Say(log, "early", null));
        if (isEarly)
        {
            return 7;
        }

        return 8;
    }

    /// <summary>Many threads at the same time, each with an array of its own.</summary>
    static long Total()
    {
        var sum = new Shared<AtomicLong>(new AtomicLong(0));
        using var a = Threads.Start(new Sum(sum, 1000));
        using var b = Threads.Start(new Sum(sum, 2000));
        using var c = Threads.Start(new Sum(sum, 3000));
        return Wait(in sum, 1000L * 999 / 2 + 2000L * 1999 / 2 + 3000L * 2999 / 2);
    }

    static long Wait(in Shared<AtomicLong> sum, long expected)
    {
        while (sum.Value.Read() != expected)
        {
        }

        return sum.Value.Read();
    }
}

sealed class Note
{
    public string Text = "";
}

sealed class Say : IJob
{
    private readonly Shared<Locked<List<string>>> _log;
    private readonly string _text;
    private Note? _note;

    public Say(Shared<Locked<List<string>>> log, string text, Note? note)
    {
        _log = log;
        _text = text;
        _note = note;
    }

    public void Run()
    {
        string text = _text;
        if (_note != null)
        {
            text += " " + _note.Text;
            _note = null;
        }

        var add = new Add(text);
        _log.Value.Change(ref add);
    }
}

struct Count : IJob
{
    public Shared<Locked<List<string>>>? Log;
    public int Number;

    public void Run()
    {
        var log = Log;
        if (log != null)
        {
            var add = new Add($"number {Number}");
            log.Value.Change(ref add);
        }
    }
}

sealed class Outer : IJob
{
    private readonly Shared<Locked<List<string>>> _log;

    public Outer(Shared<Locked<List<string>>> log)
    {
        _log = log;
    }

    public void Run()
    {
        using (var inner = Threads.Start(new Say(_log, "inner", null)))
        {
        }

        var add = new Add("outer");
        _log.Value.Change(ref add);
    }
}

sealed class Sum : IJob
{
    private readonly Shared<AtomicLong> _sum;
    private readonly int[] _numbers;

    public Sum(Shared<AtomicLong> sum, int count)
    {
        _sum = sum;
        _numbers = new int[count];
        for (int i = 0; i < count; i++)
        {
            _numbers[i] = i;
        }
    }

    public void Run()
    {
        foreach (int number in _numbers)
        {
            _sum.Value.Add(number);
        }
    }
}

readonly struct Add : IChange<List<string>>
{
    private readonly string? _text;

    public Add(string text)
    {
        _text = text;
    }

    public void Change(ref List<string> lines)
    {
        lines.Add(_text ?? "");
    }
}

struct Show : IChange<List<string>>
{
    public void Change(ref List<string> lines)
    {
        foreach (string line in lines)
        {
            Console.WriteLine(line);
        }
    }
}
