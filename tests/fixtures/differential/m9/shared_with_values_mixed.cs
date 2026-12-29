using System;
using System.Collections.Generic;
using SafeSharp;

record struct Point(int X, int Y);
record struct Labelled(Shared<List<Point>>? Points, string? Label, (int, Shared<string>?)? Extra);
interface IShape { [System.Diagnostics.Contracts.Pure] (int, int?) Size(); }
sealed class Square : IShape { public int A; public (int, int?) Size() => (A, A > 2 ? A * A : null); }
sealed class Box<T> where T : unmanaged { public T Value; public (T, Shared<Point>?) Both() => (Value, new Shared<Point>(new Point(1, 2))); }
struct Pop : IChange<Queue<(int, Shared<string>?)>>
{
    public (int, Shared<string>?)? Result;
    public void Change(ref Queue<(int, Shared<string>?)> content) { Result = content.TryDequeue(out var item) ? item : null; }
}
struct Wait : IAttempt<(int, Shared<string>?)>
{
    public Shared<string>? Got;
    public bool CanChange(in (int, Shared<string>?) content) => content.Item2 != null;
    public void Change(ref (int, Shared<string>?) content) { (Got, content) = (content.Item2, (content.Item1 + 1, null)); }
}
struct Give : IChange<(int, Shared<string>?)>
{
    public string? Text;
    public void Change(ref (int, Shared<string>?) content) { content.Item2 = new Shared<string>(Text ?? "none"); }
}
readonly record struct Giver(Shared<Locked<(int, Shared<string>?)>>? To, (string? Text, int Times) What) : IJob
{
    public void Run()
    {
        if (To == null) { return; }
        var give = new Give { Text = What.Text };
        for (int i = 0; i < What.Times; i++) { To.Value.Change(ref give); }
    }
}
static class Program
{
    static bool Find(in Labelled value, out (Shared<List<Point>>? Points, int Count) found)
    {
        found = (value.Points, value.Points == null ? 0 : value.Points.Value.Count);
        return found.Points != null;
    }
    static T? First<T>(T[] items) where T : unmanaged => items.Length > 0 ? items[0] : null;
    static (Shared<T>, int) Wrap<T>(T value) where T : unmanaged => (new Shared<T>(value), 1);
    static int Total((Shared<string>?, int)[] items) { int n = 0; foreach (var (s, k) in items) { n += k + (s == null ? 0 : s.Value.Length); } return n; }
    static string Kind(in Labelled value) => value.Label == "a" ? "A" : value.Extra == null ? "no extra" : value.Extra.Value.Item1 > 3 ? "big" : "other";
    static int Main()
    {
        var points = new Shared<List<Point>>(new List<Point> { new(1, 2), new(3, 4) });
        var one = new Labelled(points, "a", null);
        var two = one with { Label = "b", Extra = (5, new Shared<string>("five")) };
        var three = two with { Extra = (1, null), Points = null };
        Console.WriteLine($"{Kind(in one)} {Kind(in two)} {Kind(in three)}");
        if (Find(in two, out var found)) { foreach (var (x, y) in found.Points!.Value) { Console.Write($"{x}-{y} "); } }
        Console.WriteLine($"{Find(in three, out _)} {found.Count}");
        two.Extra = null;
        (one.Points, two.Points) = (null, one.Points);
        Console.WriteLine($"{one.Points == null} {two.Points == points} {found.Points == points}");
        foreach (var point in points.Value) { var (x, _) = point; Console.Write(x); }
        Console.WriteLine();
        var shapes = new Shared<IShape>?[] { new Shared<IShape>(new Square { A = 2 }), new Shared<IShape>(new Square { A = 3 }) };
        foreach (var shape in shapes) { var (a, area) = shape!.Value.Size(); Console.Write($"{a}/{area ?? 0} "); }
        Console.WriteLine();
        var (value, share) = new Box<int> { Value = 9 }.Both();
        Console.WriteLine($"{value} {share!.Value.Y} {share.Value == new Point(1, 2)}");
        var firsts = First(new[] { 4 });
        var arr = new[] { (new Shared<string>("q"), 3) };
        var (wrapped, _) = Wrap(new Point(5, 6));
        Console.WriteLine($"{wrapped.Value.X} {Total(new (Shared<string>?, int)[] { (null, 4), (arr[0].Item1, 5) })}");
        Console.WriteLine($"{firsts ?? 0} {arr[0].Item1.Value} {First(new int[0]) == null}");
        var items = new Queue<(int, Shared<string>?)>();
        items.Enqueue((1, arr[0].Item1));
        items.Enqueue((2, null));
        var queue = new Shared<Locked<Queue<(int, Shared<string>?)>>>(new Locked<Queue<(int, Shared<string>?)>>(items));
        for (int i = 0; i < 3; i++)
        {
            var pop = new Pop();
            queue.Value.Change(ref pop);
            Console.Write(pop.Result == null ? "empty" : $"{pop.Result.Value.Item1}{pop.Result.Value.Item2 == arr[0].Item1} ");
        }
        Console.WriteLine();
        var slot = new Shared<Locked<(int, Shared<string>?)>>(new Locked<(int, Shared<string>?)>((0, null)));
        using (Worker? giver = Threads.Start(new Giver(slot, ("gift", 1))))
        {
            var wait = new Wait();
            slot.Value.WaitFor(ref wait);
            Console.WriteLine($"{wait.Got!.Value} {giver == null}");
        }
        return 0;
    }
}
