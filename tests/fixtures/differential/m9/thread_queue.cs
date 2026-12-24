using System;
using System.Collections.Generic;
using SafeSharp;

namespace Demo;

internal sealed class Shared
{
    public Shared() { Queue = new Locked<Queue<string>>(new Queue<string>(2000)); Sum = new Locked<Total>(new Total()); }
    public Locked<Queue<string>> Queue { get; }
    public Locked<Total> Sum { get; }
}

internal sealed class Total { public long Value; public int Items; public string? Last; }

internal struct Put : IChange<Queue<string>>
{
    private readonly string? _text;
    public Put(string text) { _text = text; }
    public void Change(ref Queue<string> value) { value.Enqueue(_text ?? ""); }
}

internal struct Take : IAttempt<Queue<string>>
{
    public string? Text;
    public bool CanChange(in Queue<string> value) { return value.Count > 0; }
    public void Change(ref Queue<string> value) { Text = value.Dequeue(); }
}

internal struct Add : IChange<Total>
{
    private readonly string? _text;
    public Add(string text) { _text = text; }
    public void Change(ref Total value) { value.Value += _text!.Length; value.Items++; value.Last = _text; }
}

internal struct Get : IChange<Total>
{
    public long Value; public int Items;
    public void Change(ref Total value) { Value = value.Value; Items = value.Items; }
}

internal sealed class Worker : IWork<Shared>
{
    private readonly string _name = "worker" + new string('x', 3);
    public void Run(int thread, in Shared shared)
    {
        if (thread % 2 == 0)
        {
            for (int i = 0; i < 500; i++)
            {
                string text = _name;
                var put = new Put(i % 3 == 0 ? text : text + i.ToString());
                shared.Queue.Change(ref put);
            }
        }
        else
        {
            for (int i = 0; i < 500; i++)
            {
                var take = new Take();
                shared.Queue.WaitFor(ref take);
                var add = new Add(take.Text ?? "");
                shared.Sum.Change(ref add);
            }
        }
        Console.WriteLine($"thread {"done"}");
    }
}

internal static class Program
{
    private static int Main()
    {
        var shared = new Shared();
        var worker = new Worker();
        Threads.Run(8, in worker, in shared);
        var get = new Get();
        shared.Sum.Change(ref get);
        Console.WriteLine($"{get.Items} {get.Value}");
        return 0;
    }
}
