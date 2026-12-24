using System;
using SafeSharp;

struct Point { public int X; public double Y; }
enum Why { None, Low, High }

sealed class Box { public Result<int, Why> Last { get; set; } = new Err<Why>(Why.None); private Option<Point> _p = new None(); public bool Has => _p.IsSome; public void Set(in Option<Point> p) { _p = p; } public Point Get() => _p.Unwrap(); }

union Shape(Point, int);

static class Program
{
    static Result<T, E> Good<T, E>(T value) where T : unmanaged where E : unmanaged => new Ok<T>(value);
    static Option<U> Then<T, U>(Option<T> o, U value) where T : unmanaged where U : unmanaged => o is Some<T> ? new Some<U>(value) : new None();
    static bool Try(int i, out Result<int, Why> r) { r = i > 3 ? new Err<Why>(Why.High) : new Ok<int>(i); return r.IsOk; }
    static void Flip(ref Result<int, Why> r) { r = r switch { Ok<int> => new Err<Why>(Why.Low), Err<Why> e => new Ok<int>((int)e.Error) }; }
    static Result<Ok<int>, None> Odd() => new Ok<Ok<int>>(new Ok<int>(4));

    static int Main()
    {
        var a = Good<double, Why>(double.NaN);
        Console.WriteLine($"{a.IsOk} {a.IsErr} {(a.Unwrap() == a.Unwrap() ? 1 : 0)}");
        Console.WriteLine($"{Then(new Option<int>(new Some<int>(1)), 'x').Unwrap()} {Then<int, bool>(new None(), true).IsNone}");
        Console.WriteLine($"{Try(2, out var r)} {r.Unwrap()} {Try(5, out r)} {(int)r.UnwrapErr()}");
        Flip(ref r); Console.WriteLine(r.Unwrap()); Flip(ref r); Console.WriteLine((int)r.UnwrapErr());
        var b = new Box(); Console.WriteLine($"{b.Has} {(int)b.Last.UnwrapErr()}");
        Option<Point> at = new Some<Point>(new Point { X = 3, Y = 0.5 }); b.Set(in at); b.Last = r; Console.WriteLine($"{b.Has} {b.Get().X} {(int)b.Last.UnwrapErr()}");
        Console.WriteLine(Odd().Unwrap().Value);
        Option<ulong> big = new Some<ulong>(ulong.MaxValue);
        switch (big) { case Some<ulong> s: Console.WriteLine($"{s.Value}"); break; case None: return 1; }
        var none = new None(); Option<sbyte> small = none; Console.WriteLine(small is None);
        return Try(9, out r) ? 0 : r is Err<Why> w ? (int)w.Error : 5;
    }
}
