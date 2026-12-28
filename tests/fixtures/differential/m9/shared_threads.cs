using System;
using System.Collections.Generic;
using SafeSharp;

/// <summary>Every thread makes and drops many shares of the same objects, and the last one can be on any thread.</summary>
static class Program
{
    static int Main()
    {
        var words = new Dictionary<string, Shared<Word>>();
        foreach (var text in new string[] { "red", "green", "blue" })
        {
            words.Add(text, new Shared<Word>(new Word(text)));
        }

        var results = new Shared<Locked<Results>>(new Locked<Results>(new Results()));
        var work = new Work(words["green"], results);
        words.Remove("green");
        Threads.Run(8, in work, in words);
        var read = new Read();
        results.Value.Change(ref read);
        Console.WriteLine(read.Count);
        Console.WriteLine(read.Length);
        Console.WriteLine(read.Same);

        // The queue has the only shares, and the threads empty it.
        var queue = new Shared<Locked<Queue<Shared<Word>>>>(new Locked<Queue<Shared<Word>>>(new Queue<Shared<Word>>()));
        for (int i = 0; i < 2000; i++)
        {
            var fill = new Fill { Word = new Shared<Word>(new Word($"word {i / 2}")) };
            queue.Value.Change(ref fill);
            queue.Value.Change(ref fill);
        }

        var drain = new Drain(queue);
        var total = new Locked<long>(0);
        Threads.Run(4, in drain, in total);
        var sum = new Sum();
        total.Change(ref sum);
        Console.WriteLine(sum.Value);
        return 0;
    }
}

sealed class Word
{
    public string Text { get; }

    public Word(string text)
    {
        Text = text;
    }
}

sealed class Results
{
    public List<Shared<Word>> Words = new List<Shared<Word>>();
}

sealed class Work : IWork<Dictionary<string, Shared<Word>>>
{
    private readonly Shared<Word> _own;
    private readonly Shared<Locked<Results>> _results;

    public Work(Shared<Word> own, Shared<Locked<Results>> results)
    {
        _own = own;
        _results = results;
    }

    public void Run(int thread, in Dictionary<string, Shared<Word>> words)
    {
        for (int i = 0; i < 2000; i++)
        {
            var word = i % 3 == 0 ? _own : words[i % 3 == 1 ? "red" : "blue"];
            var other = word;
            word = _own;
            if (i % 100 == 0)
            {
                var add = new Add { Word = other };
                _results.Value.Change(ref add);
            }
        }
    }
}

struct Add : IChange<Results>
{
    public Shared<Word>? Word;

    public void Change(ref Results results)
    {
        if (Word != null)
        {
            results.Words.Add(Word);
        }
    }
}

struct Read : IChange<Results>
{
    public int Count;
    public int Length;
    public int Same;

    public void Change(ref Results results)
    {
        Count = results.Words.Count;
        foreach (var word in results.Words)
        {
            Length += word.Value.Text.Length;
            Same += word == results.Words[0] ? 1 : 0;
        }
    }
}

struct Fill : IChange<Queue<Shared<Word>>>
{
    public Shared<Word>? Word;

    public void Change(ref Queue<Shared<Word>> queue)
    {
        if (Word != null)
        {
            queue.Enqueue(Word);
        }
    }
}

struct Next : IChange<Queue<Shared<Word>>>
{
    public Shared<Word>? Word;

    public void Change(ref Queue<Shared<Word>> queue)
    {
        Word = null;
        if (queue.Count > 0)
        {
            Word = queue.Dequeue();
        }
    }
}

struct Sum : IChange<long>
{
    public long Value;

    public void Change(ref long value)
    {
        value += Value;
        Value = value;
    }
}

sealed class Drain : IWork<Locked<long>>
{
    private readonly Shared<Locked<Queue<Shared<Word>>>> _queue;

    public Drain(Shared<Locked<Queue<Shared<Word>>>> queue)
    {
        _queue = queue;
    }

    public void Run(int thread, in Locked<long> total)
    {
        var sum = new Sum();
        var next = new Next();
        _queue.Value.Change(ref next);
        while (next.Word != null)
        {
            sum.Value += next.Word.Value.Text.Length;
            _queue.Value.Change(ref next);
        }

        total.Change(ref sum);
    }
}
